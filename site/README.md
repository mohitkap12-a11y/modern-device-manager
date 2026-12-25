# Website

The page at https://mohitkap12-a11y.github.io/modern-device-manager/. Plain HTML, CSS and a little JavaScript, with no packages to install.

- `index.html`, `style.css` and `site.js` are the page. Words in `{{ }}` are filled in by `build.mjs`.
- `build.mjs` writes `_site`. It asks GitHub for the newest release and puts its version, date, sizes, links and SHA-256 sums on the page.
- `release.json` is a saved copy of a release, for working offline.

Try it on your PC with Node 22 or newer:

```
node site/build.mjs --offline
npx http-server _site
```

The *Website* workflow publishes the page when `site/` changes on `main`, and after each release.

## Add the launch film

Put the video and a still picture in `site/film/`, then set `film` in `site.json`:

```json
"film": { "title": "See it in 48 seconds", "src": "film/launch.mp4", "poster": "film/launch.jpg" }
```

The section appears above the download and stays off the page until then. GitHub refuses files over 100 MB, so use a 1080p version.

## Pictures

Every picture has a light and a dark version, in AVIF and WebP. The windows are redrawn from the app with sample devices, except for the two driver windows under "More control when you need it", which are cut from the real app. The desk and the cable are 3D renders. If the app changes, change these too.
