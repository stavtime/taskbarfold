(() => {
  const demo = document.getElementById('demo');
  const assets = new URL('apps/', document.currentScript.src);
  const en = document.documentElement.lang === 'en';
  const flyout = demo.querySelector('.flyout');
  const groupButtons = demo.querySelector('.group-buttons');
  const grid = demo.querySelector('.shortcuts');
  const search = demo.querySelector('input');
  const feedback = demo.querySelector('.feedback');
  const swatches = demo.querySelector('.swatches');
  const clock = demo.querySelector('time');
  const apps = {
    chrome: 'Chrome', figma: 'Figma', vscode: 'VS Code', telegram: 'Telegram',
    notion: 'Notion', slack: 'Slack', word: 'Word', excel: 'Excel',
    photoshop: 'Photoshop', illustrator: 'Illustrator', blender: 'Blender',
    inkscape: 'Inkscape', aftereffects: 'After Effects', lightroom: 'Lightroom',
    premiere: 'Premiere', spotify: 'Spotify', vlc: 'VLC', discord: 'Discord',
    steam: 'Steam', obs: 'OBS', firefox: 'Firefox', audacity: 'Audacity', youtube: 'YouTube'
  };
  const groups = [
    {
      name: en ? 'Work' : 'Работа', color: 'azure',
      apps: ['chrome', 'figma', 'vscode', 'telegram', 'notion', 'slack', 'word', 'excel'],
      glyph: 'work'
    },
    {
      name: en ? 'Design' : 'Дизайн', color: 'purple',
      apps: ['photoshop', 'illustrator', 'figma', 'blender', 'inkscape', 'aftereffects', 'lightroom', 'premiere'],
      glyph: 'design'
    },
    {
      name: en ? 'Media' : 'Медиа', color: 'orange',
      apps: ['spotify', 'vlc', 'discord', 'steam', 'obs', 'firefox', 'audacity', 'youtube'],
      glyph: 'media'
    }
  ];
  const colors = {
    azure: en ? 'Blue' : 'Синий', purple: en ? 'Purple' : 'Фиолетовый',
    pink: en ? 'Pink' : 'Розовый', red: en ? 'Red' : 'Красный',
    orange: en ? 'Orange' : 'Оранжевый',
    green: en ? 'Green' : 'Зелёный', aqua: en ? 'Turquoise' : 'Бирюзовый',
    slate: en ? 'Slate' : 'Серый'
  };
  let group = groups[0];
  let selected = 0;
  let reopenTimer;

  function icon(id) {
    const img = new Image();
    img.alt = '';
    img.src = new URL(id + '.svg', assets);
    img.draggable = false;
    return img;
  }

  function select(index) {
    selected = index;
    Array.from(grid.children).forEach((item, i) => item.classList.toggle('selected', i === index));
  }

  function renderApps() {
    const query = search.value.toLowerCase().trim();
    grid.replaceChildren();
    for (const id of group.apps) {
      if (!apps[id].toLowerCase().includes(query)) continue;
      const tile = document.createElement('button');
      tile.dataset.id = id;
      if (!query) tile.dataset.key = grid.children.length + 1;
      tile.title = apps[id] + (en ? ' · Demo launch' : ' · Демо запуска');
      tile.draggable = true;
      const label = document.createElement('span');
      label.textContent = apps[id];
      tile.append(icon(id), label);
      grid.append(tile);
    }
    demo.querySelector('.no-results').hidden = grid.childElementCount > 0;
    select(0);
  }

  function paint() {
    flyout.dataset.color = group.color;
    for (const item of swatches.children) {
      item.setAttribute('aria-pressed', String(item.dataset.color === group.color));
    }
    groups.forEach((entry, i) => {
      const button = groupButtons.children[i];
      if (button.dataset.color !== entry.color) {
        button.dataset.color = entry.color;
        button.firstElementChild.src = new URL('../groups/' + entry.glyph + '-' + entry.color + '.png', assets);
      }
      button.setAttribute('aria-expanded', String(entry === group && !flyout.inert));
    });
  }

  function toggle(open, launched) {
    clearTimeout(reopenTimer);
    flyout.inert = !open;
    flyout.classList.toggle('closed', !open);
    feedback.replaceChildren();
    if (open) {
      search.value = '';
      demo.querySelector('#group-name').textContent = group.name;
      renderApps();
    } else if (launched) {
      feedback.append(icon(launched), (en ? 'Demo launch · ' : 'Демо запуска · ') + apps[launched]);
      reopenTimer = setTimeout(() => toggle(true), 1500);
    } else {
      feedback.textContent = en ? 'Choose a group on the taskbar' : 'Выбери группу на панели задач';
    }
    paint();
  }

  function launch(tile) {
    if (!tile) return;
    if (flyout.contains(document.activeElement)) groupButtons.children[groups.indexOf(group)].focus({ preventScroll: true });
    toggle(false, tile.dataset.id);
  }

  for (const entry of groups) {
    const button = document.createElement('button');
    button.title = entry.name;
    button.setAttribute('aria-label', entry.name);
    const glyph = new Image();
    glyph.alt = '';
    glyph.draggable = false;
    button.append(glyph);
    button.addEventListener('click', () => {
      const open = entry !== group || flyout.inert;
      group = entry;
      toggle(open);
    });
    groupButtons.append(button);
  }

  for (const [color, name] of Object.entries(colors)) {
    const button = document.createElement('button');
    button.dataset.color = color;
    button.title = name;
    button.setAttribute('aria-label', name);
    button.addEventListener('click', () => {
      group.color = color;
      if (flyout.inert) toggle(true);
      else paint();
    });
    swatches.append(button);
  }

  search.addEventListener('input', renderApps);
  grid.addEventListener('click', event => launch(event.target.closest('button')));
  grid.addEventListener('pointerover', event => {
    const tile = event.target.closest('button');
    if (tile) select(Array.from(grid.children).indexOf(tile));
  });

  // Keep shortcuts scoped to the demo, so the rest of the page scrolls normally.
  demo.addEventListener('keydown', event => {
    if (event.altKey || event.ctrlKey || event.metaKey || event.isComposing || flyout.inert) return;
    const key = event.key;
    const count = grid.childElementCount;
    const offset = { ArrowUp: -4, ArrowDown: 4, ArrowLeft: -1, ArrowRight: 1 }[key];
    if (key === 'Escape') {
      if (search.value) {
        search.value = '';
        renderApps();
      } else {
        groupButtons.children[groups.indexOf(group)].focus({ preventScroll: true });
        toggle(false);
      }
    } else if (offset && count && flyout.contains(event.target)) {
      if (event.target === search && Math.abs(offset) === 1 && search.value) return;
      const current = event.target === search ? selected : Array.from(grid.children).indexOf(event.target);
      select(Math.min(count - 1, Math.max(0, current + offset)));
      if (event.target !== search) grid.children[selected].focus();
    } else if (key === 'Enter' && event.target === search) {
      launch(grid.children[selected]);
    } else if (!search.value && /^[1-9]$/.test(key)) {
      launch(grid.children[Number(key) - 1]);
    } else if (event.target !== search && /^\p{L}$/u.test(key)) {
      search.focus({ preventScroll: true });
      search.value = key;
      renderApps();
    } else {
      return;
    }
    event.preventDefault();
  });

  // Reorder only the current in-memory group. Ignore drops from other windows.
  let dragged;
  grid.addEventListener('dragstart', event => {
    dragged = event.target.closest('button');
    event.dataTransfer.setData('text/plain', dragged.dataset.id);
    event.dataTransfer.effectAllowed = 'move';
    dragged.classList.add('dragging');
  });
  grid.addEventListener('dragover', event => {
    if (!dragged) return;
    event.preventDefault();
    const target = event.target.closest('button');
    for (const item of grid.children) item.classList.toggle('target', target === item && target !== dragged);
  });
  grid.addEventListener('dragend', () => {
    dragged = null;
    for (const item of grid.children) item.classList.remove('dragging', 'target');
  });
  grid.addEventListener('drop', event => {
    if (!dragged) return;
    event.preventDefault();
    const target = event.target.closest('button');
    if (!target || target === dragged) return;
    const from = group.apps.indexOf(dragged.dataset.id);
    const to = group.apps.indexOf(target.dataset.id);
    group.apps.splice(to, 0, group.apps.splice(from, 1)[0]);
    dragged = null;
    renderApps();
  });

  function updateClock() {
    clock.textContent = new Date().toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
  }

  updateClock();
  setInterval(updateClock, 15000);
  toggle(true);
  demo.hidden = false;
})();
