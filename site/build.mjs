// Builds the website into _site. Needs Node 22 or newer and nothing else.
//   node site/build.mjs            uses the newest release on GitHub
//   node site/build.mjs --offline  uses site/release.json, for working on the page
import { createHash } from 'node:crypto';
import { cpSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url)), out = join(here, '..', '_site');
const site = JSON.parse(readFileSync(join(here, 'site.json'), 'utf8'));
const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);

/* the release */
async function newest() {
  const headers = { 'User-Agent': 'site-build', Accept: 'application/vnd.github+json' };
  if (process.env.GITHUB_TOKEN) headers.Authorization = `Bearer ${process.env.GITHUB_TOKEN}`;
  const r = await fetch(`https://api.github.com/repos/${site.repo}/releases/latest`, { headers });
  if (!r.ok) throw new Error(`GitHub answered ${r.status} for the newest release`);
  const j = await r.json();
  const files = j.assets.map((a) => ({ name: a.name, size: a.size, url: a.browser_download_url }));
  const list = files.find((f) => f.name === 'SHA256SUMS.txt');
  if (!list) throw new Error('The release has no SHA256SUMS.txt');
  const sums = await (await fetch(list.url, { headers: { 'User-Agent': 'site-build' } })).text();
  return { tag: j.tag_name, notes: j.html_url, published: j.published_at, files, sums };
}
const rel = process.argv.includes('--offline') ? JSON.parse(readFileSync(join(here, 'release.json'), 'utf8')) : await newest();
const version = rel.tag.replace(/^v/, '');
const hash = Object.fromEntries(rel.sums.trim().split('\n').map((l) => l.trim().split(/\s+\*?/)).map(([h, n]) => [n, h.toLowerCase()]));
const file = (arch, kind) => {
  const f = rel.files.find((x) => x.name.endsWith(`-${arch}-${kind}.exe`));
  if (!f) throw new Error(`The release has no ${arch} ${kind} file`);
  if (!/^[0-9a-f]{64}$/.test(hash[f.name] ?? '')) throw new Error(`SHA256SUMS.txt has no line for ${f.name}`);
  return f;
};
const mb = (n) => `${(n / 1048576).toFixed(1)}\u00a0MB`; // as File Explorer counts

/* pictures: one per theme, AVIF with WebP behind it */
const pic = (name, { alt = '', cls = '', w, h, widths, sizes, first = false, tall = '' }) => {
  const set = (n, ext, ws) => ws.map((x) => `img/${n}-${x}.${ext} ${x}w`).join(', ');
  const src = (n, ws, media) => ['avif', 'webp'].map((e) => `<source media="${media}" type="image/${e}" srcset="${set(n, e, ws)}" sizes="${sizes}">`).join('');
  const narrow = tall ? src(`${tall}-dark`, [900, 1500], '(max-width:1080px) and (prefers-color-scheme:dark)') + src(`${tall}-light`, [900, 1500], '(max-width:1080px)') : '';
  return `<picture class="${cls}">${narrow}${src(`${name}-dark`, widths, '(prefers-color-scheme:dark)')}${src(`${name}-light`, widths, 'all')}<img src="img/${name}-light-${widths[0]}.webp" width="${w}" height="${h}" alt="${esc(alt)}" ${first ? 'fetchpriority="high"' : 'loading="lazy"'} decoding="async"></picture>`;
};
const single = (name, alt, cls) => `<picture class="${cls}">${['avif', 'webp'].map((e) => `<source type="image/${e}" srcset="${[1200, 2330].map((x) => `img/${name}-${x}.${e} ${x}w`).join(', ')}" sizes="(max-width:700px) 178vw, (max-width:1360px) 92vw, 1216px">`).join('')}<img src="img/${name}-1200.webp" width="1165" height="792" alt="${esc(alt)}" loading="lazy" decoding="async"></picture>`;

const film = site.film ? `<section class="film wrap" id="film">
  <h2>${esc(site.film.title)}</h2>
  <video controls preload="none" playsinline poster="${esc(site.film.poster)}"><source src="${esc(site.film.src)}" type="video/mp4"></video>
</section>` : '';

const app = {
  '@context': 'https://schema.org', '@type': 'SoftwareApplication', name: 'Modern Device Manager', operatingSystem: 'Windows 10, Windows 11',
  applicationCategory: 'UtilitiesApplication', softwareVersion: version, url: site.url, downloadUrl: `${site.url}#download`, releaseNotes: rel.notes, image: `${site.url}img/share.jpg`,
  offers: { '@type': 'Offer', price: '0', priceCurrency: 'USD' }, author: { '@type': 'Person', name: site.repo.split('/')[0], url: `https://github.com/${site.repo.split('/')[0]}` },
};

const values = {
  url: site.url, repo: site.repo, owner: site.repo.split('/')[0], version: esc(version), notes: esc(rel.notes),
  date: new Date(rel.published).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' }),
  hero: pic('hero', { cls: 'shot', w: 2592, h: 1296, widths: [1600, 2592], sizes: '(max-width:1080px) 100vw, max(100vw, 1120px)', first: true, tall: 'hero-tall', alt: 'A desk with a monitor, keyboard, mouse, headphones and webcam. The monitor shows Modern Device Manager with the webcam selected and working.' }),
  band: pic('plug', { cls: 'shot', w: 2560, h: 1200, widths: [1280, 2560], sizes: 'max(100vw, 1100px)', alt: 'A USB-C cable about to go into the side of a laptop.' }),
  window: single('window-light', 'The start page of Modern Device Manager in light mode.', 'day') + single('window-dark', 'The same window in dark mode.', 'night'),
  film,
  sums: ['x64', 'arm64'].flatMap((a) => ['setup', 'portable'].map((k) => file(a, k))).map((f) => `<div><dt>${esc(f.name)}</dt><dd>${hash[f.name]}</dd></div>`).join(''),
};
for (const a of ['x64', 'arm64']) for (const k of ['setup', 'portable']) {
  const f = file(a, k);
  Object.assign(values, { [`${a}.${k}.url`]: esc(f.url), [`${a}.${k}.name`]: esc(f.name), [`${a}.${k}.size`]: mb(f.size) });
}

const fill = (html) => html
  .replace(/\{\{hash:([\w.]+)\}\}/g, (_, f) => createHash('sha256').update(readFileSync(join(here, f))).digest('hex').slice(0, 10))
  .replace(/\{\{(tile|card):(\w+):([^}]+)\}\}/g, (_, t, n, alt) => pic(n, t === 'tile' ? { w: 960, h: 720, widths: [960, 1600], sizes: '(max-width:820px) 92vw, 52vw', alt } : { w: 640, h: 440, widths: [640, 1280], sizes: '(max-width:820px) 92vw, 30vw', alt }))
  .replace(/\{\{([\w.]+)\}\}/g, (m, k) => { if (!(k in values)) throw new Error(`Nothing to put in ${m}`); return values[k]; });

rmSync(out, { recursive: true, force: true });
mkdirSync(out, { recursive: true });
const page = fill(readFileSync(join(here, 'index.html'), 'utf8')).replace('</head>', `<script type="application/ld+json">${JSON.stringify(app).replace(/</g, '\\u003c')}</script>\n</head>`);
for (const [, f] of page.matchAll(/(?:src|srcset|href|poster)="((?:img|fonts|film)\/[^"]+)"/g))
  for (const p of f.split(', ').map((x) => x.split(' ')[0])) if (!existsSync(join(here, p))) throw new Error(`Missing file: site/${p}`);
writeFileSync(join(out, 'index.html'), page);
writeFileSync(join(out, '404.html'), fill(readFileSync(join(here, '404.html'), 'utf8')));
for (const f of ['style.css', 'site.js', 'icon.svg', 'img', 'fonts', 'film']) if (existsSync(join(here, f))) cpSync(join(here, f), join(out, f), { recursive: true });
console.log(`Built _site for version ${version}`);
