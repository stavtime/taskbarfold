(() => {
  const header = document.querySelector('.header');
  const menu = header.querySelector('.menu-toggle');

  function toggleMenu(open) {
    header.classList.toggle('expanded', open);
    menu.setAttribute('aria-expanded', String(open));
  }

  menu.hidden = false;
  menu.addEventListener('click', () => {
    const open = !header.classList.contains('expanded');
    toggleMenu(open);
    if (open) header.querySelector('nav a').focus({ preventScroll: true });
  });
  header.addEventListener('focusout', event => {
    if (!header.contains(event.relatedTarget)) toggleMenu(false);
  });
  document.addEventListener('click', event => {
    if (!menu.contains(event.target)) toggleMenu(false);
  });
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && header.classList.contains('expanded')) {
      toggleMenu(false);
      menu.focus();
    }
  });

  // Keep the instructions in the document when dialogs or scripts are unavailable.
  const dialog = document.querySelector('dialog');
  if (dialog.showModal) {
    dialog.append(document.getElementById('how'));
    const showGuide = () => {
      if (header.classList.contains('expanded')) menu.focus({ preventScroll: true });
      dialog.showModal();
      dialog.scrollTop = 0;
    };
    for (const link of document.querySelectorAll('[data-guide]')) {
      link.setAttribute('aria-haspopup', 'dialog');
      link.addEventListener('click', event => {
        event.preventDefault();
        showGuide();
      });
    }
    dialog.addEventListener('click', event => {
      if (event.target !== dialog) return;
      const rect = dialog.getBoundingClientRect();
      if (event.clientX < rect.left || event.clientX > rect.right ||
          event.clientY < rect.top || event.clientY > rect.bottom) dialog.close();
    });
    if (location.hash === '#how') showGuide();
  }

  const choices = document.querySelector('.choices');
  function selectBuild(id) {
    for (const button of choices.querySelectorAll('button')) {
      const target = button.getAttribute('aria-controls');
      button.setAttribute('aria-pressed', String(target === id));
      document.getElementById(target).hidden = target !== id;
    }
  }

  choices.hidden = false;
  choices.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (button) selectBuild(button.getAttribute('aria-controls'));
  });
  selectBuild(location.hash === '#portable' ? 'portable' : 'installer');

  // The app opens this section from its consent controls.
  const privacy = document.getElementById('privacy');
  function revealPrivacy() {
    if (location.hash === '#privacy') privacy.open = true;
  }
  revealPrivacy();
  window.addEventListener('hashchange', revealPrivacy);
  document.querySelector('a[href="#privacy"]').addEventListener('click', () => { privacy.open = true; });

  const root = document.documentElement;
  const theme = document.getElementById('theme');
  const en = root.lang === 'en';
  function setTheme(light) {
    root.dataset.theme = light ? 'light' : 'dark';
    theme.textContent = en
      ? (light ? 'Dark theme' : 'Light theme')
      : (light ? 'Тёмная тема' : 'Светлая тема');
  }

  theme.hidden = false;
  let light = false;
  try { light = localStorage.getItem('tbf-theme') === 'light'; } catch {}
  setTheme(light);
  theme.addEventListener('click', () => {
    setTheme(root.dataset.theme !== 'light');
    try { localStorage.setItem('tbf-theme', root.dataset.theme); } catch {}
  });
})();
