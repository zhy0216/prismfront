const get = selector => document.querySelector(selector);
const all = selector => [...document.querySelectorAll(selector)];
const heroes = JSON.parse(get('#hero-data').textContent);
const picks = all('.portraits button');
const factions = all('.factions button');
const artwork = all('.backdrop');
const menu = get('.menu');
const links = all('nav a');
const sections = links.map(link => get(link.hash));

function setMenu(open) {
  menu.setAttribute('aria-expanded', open);
  get('nav').classList.toggle('open', open);
}

menu.addEventListener('click', () => {
  const open = menu.getAttribute('aria-expanded') !== 'true';
  setMenu(open);
  if (open) links[0].focus({ preventScroll: true });
});
document.addEventListener('click', event => {
  if (!menu.contains(event.target)) setMenu(false);
});
document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && menu.getAttribute('aria-expanded') === 'true') {
    setMenu(false);
    menu.focus();
  }
});
document.addEventListener('focusin', event => {
  if (!get('header').contains(event.target)) setMenu(false);
});

let previous;
function updateNavigation() {
  const bottom = window.scrollY + window.innerHeight >= document.documentElement.scrollHeight - 2;
  const current = bottom ? links.length - 1 :
    sections.findLastIndex(section => section.getBoundingClientRect().top < innerHeight * .4);
  if (current === previous) return;
  previous = current;
  for (const link of links) link.removeAttribute('aria-current');
  links[current]?.setAttribute('aria-current', 'location');
}

window.addEventListener('scroll', updateNavigation, { passive: true });
window.addEventListener('resize', updateNavigation);
updateNavigation();

function select(buttons, active) {
  for (const button of buttons) button.setAttribute('aria-pressed', button === active);
}

// Inset the crop slightly to keep neighboring paintings out of the circle.
function paint(element, hero) {
  const { atlas, cell, columns } = hero;
  const position = n => (n * 102 + 1) / (columns * 102 - 100) * 100 + '%';
  element.style.setProperty('--portrait', 'url("images/' + atlas + '.webp")');
  element.style.backgroundSize = columns * 102 + '%';
  element.style.backgroundPosition = position(cell % columns) + ' ' + position(Math.floor(cell / columns));
}

const gallery = get('#heroes');
const roster = get('.roster');
const painting = get('.painting');
function showHero(id) {
  const hero = heroes[id];
  select([...roster.children], roster.querySelector('[data-id="' + id + '"]'));
  painting.alt = hero.name + ' · ' + hero.theme;
  painting.dataset.src = 'images/PF1_HERO_' + id + '.webp';
  if (gallery.classList.contains('visible')) painting.src = painting.dataset.src;
  get('.identity h3').textContent = hero.name;
  get('.identity span').textContent = hero.theme;
  get('.card-guide').hash = 'page=' + hero.page;
  const { atk, armor = 0, health } = hero.stats;
  get('.stats').textContent = '攻击 ' + atk + '     护甲 ' + armor + '     生命 ' + health;
  const skills = get('.bio dl');
  skills.replaceChildren();
  for (const [label, item] of [['被动', hero.passive], ['主动', hero.active], ['招牌卡', hero.signature]]) {
    const title = document.createElement('dt');
    title.textContent = label + ' · ' + item.name;
    if (item.cost !== undefined) {
      const price = document.createElement('small');
      price.textContent = item.cost + ' 魔力' + (item.cooldown ? ' · 冷却 ' + item.cooldown + ' 轮' : '');
      title.append(price);
    }
    const text = document.createElement('dd');
    text.textContent = item.text;
    skills.append(title, text);
  }
}

function showFaction(id) {
  const { color } = heroes[id];
  select(factions, factions.find(button => button.dataset.faction === color));
  gallery.dataset.faction = color;
  roster.replaceChildren();
  for (const [key, hero] of Object.entries(heroes)) {
    if (hero.color !== color) continue;
    const portrait = document.createElement('span');
    paint(portrait, hero);
    const button = document.createElement('button');
    button.dataset.id = key;
    button.append(portrait, hero.name);
    button.addEventListener('click', () => showHero(key));
    roster.append(button);
  }
  showHero(id);
}

for (const button of factions) {
  const pick = picks.find(pick => heroes[pick.dataset.hero].color === button.dataset.faction);
  button.addEventListener('click', () => showFaction(pick.dataset.hero));
}

function feature(pick) {
  select(picks, pick);
  artwork.forEach((image, index) => image.classList.toggle('active', picks[index] === pick));
  const hero = heroes[pick.dataset.hero];
  get('.hero-name strong').textContent = hero.name;
  get('.hero-name span').textContent = factions.find(button => button.dataset.faction === hero.color).textContent;
  showFaction(pick.dataset.hero);
}

picks.forEach(button => button.addEventListener('click', () => feature(button)));
get('.hero-name').addEventListener('click', () => showFaction(get('.portraits [aria-pressed="true"]').dataset.hero));
feature(picks[0]);

// Load the portrait atlases and only the selected scene as the gallery approaches.
const observer = new IntersectionObserver(([entry]) => {
  if (entry.isIntersecting) {
    entry.target.classList.add('visible');
    painting.src = painting.dataset.src;
    observer.disconnect();
  }
}, { rootMargin: '300px' });
observer.observe(gallery);

get('.portraits').addEventListener('keydown', event => {
  if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
  event.preventDefault();
  const offset = event.key === 'ArrowLeft' ? -1 : 1;
  const next = picks[(picks.indexOf(event.target) + offset + picks.length) % picks.length];
  next.focus();
  feature(next);
});

let touch;
const stage = get('.hero');
stage.addEventListener('touchstart', event => {
  touch = event.touches.length === 1 ? event.touches[0] : null;
}, { passive: true });
stage.addEventListener('touchend', event => {
  if (!touch) return;
  const end = event.changedTouches[0];
  const dx = end.clientX - touch.clientX;
  if (Math.abs(dx) < 55 || Math.abs(dx) < 2 * Math.abs(end.clientY - touch.clientY)) return;
  const index = picks.findIndex(button => button.getAttribute('aria-pressed') === 'true');
  feature(picks[(index + (dx < 0 ? 1 : -1) + picks.length) % picks.length]);
}, { passive: true });

const motes = get('.motes');
for (let i = 0; i < 36; i++) {
  const particle = document.createElement('i');
  particle.style.left = Math.random() * 100 + '%';
  particle.style.top = Math.random() * 100 + '%';
  particle.style.setProperty('--size', 1 + Math.random() * 2 + 'px');
  particle.style.setProperty('--duration', 7 + Math.random() * 9 + 's');
  particle.style.setProperty('--delay', -Math.random() * 16 + 's');
  motes.append(particle);
}

const screenshot = get('.screenshot img');
for (const step of all('.steps details')) {
  step.addEventListener('toggle', () => {
    if (!step.open) return;
    screenshot.src = 'images/' + step.dataset.shot + '.webp';
    screenshot.alt = step.dataset.alt;
  });
}

// Audio is opt-in. A preview temporarily owns the sound until it closes.
const music = get('audio');
const toggle = get('.music');
const dialog = get('dialog');
const movie = get('video');
const enlarged = get('dialog img');
let resumeMusic = false;

function playMusic() {
  if (!music.src) music.src = music.dataset.src;
  music.volume = .45;
  music.play().catch(() => {
    get('.notice').textContent = '背景音乐暂时无法播放';
    setTimeout(() => get('.notice').textContent = '', 3000);
  });
}
function syncMusic() {
  toggle.setAttribute('aria-pressed', !music.paused);
  toggle.title = music.paused ? '播放背景音乐' : '暂停背景音乐';
}
music.addEventListener('playing', syncMusic);
music.addEventListener('pause', syncMusic);
toggle.addEventListener('click', () => music.paused ? playMusic() : music.pause());
window.addEventListener('pagehide', () => {
  music.pause();
  movie.pause();
});
get('.watch').addEventListener('click', () => {
  resumeMusic = !music.paused;
  music.pause();
  if (!movie.src) movie.src = movie.dataset.src;
  movie.hidden = false;
  dialog.showModal();
  movie.play().catch(() => {
    if (movie.error) {
      movie.hidden = true;
      get('dialog p').hidden = false;
    }
  });
});
for (const button of all('.zoom')) {
  button.addEventListener('click', () => {
    const image = button.querySelector('img');
    enlarged.src = image.src;
    enlarged.alt = image.alt;
    enlarged.classList.toggle('square', image === painting);
    enlarged.hidden = false;
    dialog.showModal();
  });
}
get('.close').addEventListener('click', () => dialog.close());
dialog.addEventListener('click', event => {
  if (event.target === dialog) dialog.close();
});
dialog.addEventListener('close', () => {
  movie.pause();
  movie.hidden = enlarged.hidden = get('dialog p').hidden = true;
  if (resumeMusic) playMusic();
  resumeMusic = false;
});
