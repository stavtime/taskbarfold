// The pinned shortcut starts this process on every click. Keep the CLR and WPF in
// the resident. Wire format and exit codes match PipeProtocol.cs and Program.cs.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <sddl.h>
#include <strsafe.h>

#ifndef TF_NAMESPACE
#define TF_NAMESPACE L"TaskbarFold"
#endif

namespace {
constexpr int failure = 2;
constexpr int badArguments = 64;
constexpr DWORD timeout = 8000;

struct Handle {
    HANDLE value = nullptr;
    Handle() = default;
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
    ~Handle() { if (value && value != INVALID_HANDLE_VALUE) CloseHandle(value); }
};

bool UserSid(wchar_t* result, size_t capacity) {
    Handle token;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &token.value)) return false;
    alignas(TOKEN_USER) BYTE buffer[sizeof(TOKEN_USER) + SECURITY_MAX_SID_SIZE];
    DWORD size;
    if (!GetTokenInformation(token.value, TokenUser, buffer, sizeof(buffer), &size)) return false;
    LPWSTR sid;
    if (!ConvertSidToStringSidW(reinterpret_cast<TOKEN_USER*>(buffer)->User.Sid, &sid)) return false;
    const auto hr = StringCchCopyW(result, capacity, sid);
    LocalFree(sid);
    return SUCCEEDED(hr);
}

// Migration preserves the original arguments. Normalize compact and bracketed
// IDs as well as the standard dashed form written by PinService.
bool ParseGroup(const wchar_t* text, char (&guid)[37]) {
    int length = lstrlenW(text);
    if (length == 38 && ((text[0] == L'{' && text[37] == L'}') ||
                         (text[0] == L'(' && text[37] == L')'))) {
        ++text;
        length -= 2;
    }
    if (length != 36 && length != 32) return false;
    for (int i = 0; i < 36; ++i) {
        const bool dash = i == 8 || i == 13 || i == 18 || i == 23;
        if (dash && length == 32) {
            guid[i] = '-';
            continue;
        }
        const wchar_t c = *text++;
        const bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        if (dash ? c != '-' : !hex) return false;
        guid[i] = static_cast<char>(c);
    }
    guid[36] = 0;
    return true;
}

bool StartResident() {
    wchar_t path[32768];
    const DWORD length = GetModuleFileNameW(nullptr, path, ARRAYSIZE(path));
    if (!length || length >= ARRAYSIZE(path)) return false;
    wchar_t* name = path + length;
    while (name > path && name[-1] != L'\\') --name;
    if (name == path || FAILED(StringCchCopyW(name, ARRAYSIZE(path) - (name - path), L"TaskbarFold.exe")))
        return false;

    wchar_t command[] = L"TaskbarFold.exe --tray";
    STARTUPINFOW startup{};
    startup.cb = sizeof(startup);
    PROCESS_INFORMATION process{};
    if (!CreateProcessW(path, command, nullptr, nullptr, FALSE, 0, nullptr, nullptr, &startup, &process))
        return false;
    CloseHandle(process.hThread);
    CloseHandle(process.hProcess);
    return true;
}

HANDLE Connect(const wchar_t* sid) {
    wchar_t pipe[256], instance[256], starting[256];
    StringCchPrintfW(pipe, ARRAYSIZE(pipe), L"\\\\.\\pipe\\" TF_NAMESPACE L".%s", sid);
    StringCchPrintfW(instance, ARRAYSIZE(instance), L"Local\\" TF_NAMESPACE L".Instance.%s", sid);
    StringCchPrintfW(starting, ARRAYSIZE(starting), L"Local\\" TF_NAMESPACE L".Starting.%s", sid);
    auto deadline = GetTickCount64() + timeout;
    Handle startupLock;
    for (;;) {
        HANDLE server = CreateFileW(pipe, GENERIC_READ | GENERIC_WRITE, 0, nullptr,
                                    OPEN_EXISTING, SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION, nullptr);
        if (server != INVALID_HANDLE_VALUE) return server;
        const DWORD error = GetLastError();
        if (GetTickCount64() >= deadline) return nullptr;
        if (error == ERROR_PIPE_BUSY) {
            WaitNamedPipeW(pipe, 30);
            continue;
        }
        if (error != ERROR_FILE_NOT_FOUND) return nullptr;

        // Elect a single starter across overlapping clicks. Every launcher still
        // delivers its own click. The resident's mutex covers concurrent logon.
        if (!startupLock.value) {
            startupLock.value = CreateMutexW(nullptr, FALSE, starting);
            if (!startupLock.value) return nullptr;
            if (GetLastError() != ERROR_ALREADY_EXISTS) {
                Handle resident;
                resident.value = OpenMutexW(SYNCHRONIZE, FALSE, instance);
                if (!resident.value && GetLastError() == ERROR_FILE_NOT_FOUND) {
                    if (!StartResident()) return nullptr;
                    // First-run scanning of the 150+ MB app can stall CreateProcess
                    // itself. Give the resident its full startup window after that.
                    deadline = GetTickCount64() + timeout * 2;
                }
            }
        }
        Sleep(5);
    }
}

bool Send(HANDLE pipe, const char* guid, POINT cursor) {
    ULONG pid;
    if (GetNamedPipeServerProcessId(pipe, &pid) && pid) AllowSetForegroundWindow(pid);
    char request[160];
    if (FAILED(StringCchPrintfA(request, ARRAYSIZE(request),
        "{\"command\":\"show-group\",\"groupId\":\"%s\",\"x\":%ld,\"y\":%ld}\n",
        guid, cursor.x, cursor.y))) return false;
    DWORD written;
    const DWORD length = static_cast<DWORD>(lstrlenA(request));
    if (!WriteFile(pipe, request, length, &written, nullptr) || written != length) return false;

    // A lost reply cannot be retried: ShowGroup toggles the current window.
    char response[64]{};
    DWORD used = 0;
    const auto deadline = GetTickCount64() + timeout;
    while (used < sizeof(response) - 1 && GetTickCount64() < deadline) {
        DWORD available;
        if (!PeekNamedPipe(pipe, nullptr, 0, nullptr, &available, nullptr)) return false;
        if (!available) { Sleep(1); continue; }
        DWORD read;
        if (!ReadFile(pipe, response + used, static_cast<DWORD>(sizeof(response) - 1 - used), &read, nullptr)
            || !read) return false;
        used += read;
        if (response[used - 1] == '\n')
            return lstrcmpA(response, "ok\n") == 0 || lstrcmpA(response, "ok\r\n") == 0;
    }
    return false;
}
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    POINT cursor{};
    GetCursorPos(&cursor);
    int count = 0;
    LPWSTR* args = CommandLineToArgvW(GetCommandLineW(), &count);
    char group[37];
    const bool valid = args && count == 3 && lstrcmpiW(args[1], L"--group") == 0 && ParseGroup(args[2], group);
    if (args) LocalFree(args);
    if (!valid) return badArguments;
    wchar_t sid[192];
    if (!UserSid(sid, ARRAYSIZE(sid))) return failure;
    Handle pipe;
    pipe.value = Connect(sid);
    return pipe.value && Send(pipe.value, group, cursor) ? 0 : failure;
}
