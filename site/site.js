// Picks the right download for this PC, explains what happens after a click, and copies the check command.
// The page works without it: every download is a plain link.
(() => {
  const $ = (s) => document.querySelector(s);
  const get = $('#get'), note = $('#get-note'), second = $('#second');
  const ua = navigator.userAgent, data = navigator.userAgentData;
  const windows = data ? data.platform === 'Windows' : /Windows NT/.test(ua);

  if (!windows) {
    // A phone or a Mac can't run the installer, so don't start a download that is no use there.
    get.textContent = 'See downloads';
    get.href = '#download';
    get.removeAttribute('data-get');
    note.textContent = 'Free, for Windows 10 and 11. Open this page on your PC to install it.';
    if (navigator.share && matchMedia('(pointer: coarse)').matches) {
      second.textContent = 'Send this page to my PC';
      second.href = '#';
      second.addEventListener('click', (e) => {
        e.preventDefault();
        navigator.share({ title: document.title, url: location.href.split('#')[0] }).catch(() => {});
      });
    }
  } else if (data?.getHighEntropyValues) {
    // Only Chromium browsers can tell Intel and AMD from ARM. Others keep the installer that fits most PCs.
    data.getHighEntropyValues(['architecture', 'bitness']).then(({ architecture, bitness }) => {
      const arch = architecture === 'arm' ? 'arm64' : architecture === 'x86' && bitness === '64' ? 'x64' : null;
      if (!arch) return;
      const card = $(`.card[data-arch="${arch}"]`);
      card.querySelector('.this').hidden = false;
      if (arch === 'arm64') {
        const a = card.querySelector('.btn');
        get.href = a.href;
        get.dataset.get = 'arm64.setup';
        $('#get-line').textContent = card.dataset.line;
        note.querySelector('a').textContent = 'Intel, AMD and portable versions';
      }
    }).catch(() => {});
  }

  const after = $('#after');
  if (windows && after.showModal) {
    document.addEventListener('click', (e) => {
      const a = e.target.closest('a[data-get]');
      if (!a || e.ctrlKey || e.metaKey || e.shiftKey) return;
      $('#after-file').textContent = a.href.split('/').pop();
      $('#after-again').href = a.href;
      if (!after.open) after.showModal();
    });
    after.addEventListener('click', (e) => { if (e.target === after) after.close(); });
  }

  if (matchMedia('(prefers-color-scheme: dark)').matches) $('#look-dark').checked = true;

  document.querySelectorAll('[data-copy]').forEach((b) => b.addEventListener('click', async () => {
    const code = document.getElementById(b.dataset.copy);
    try {
      await navigator.clipboard.writeText(code.textContent);
      b.textContent = 'Copied';
    } catch {
      getSelection().selectAllChildren(code);
      b.textContent = 'Press Ctrl+C';
    }
    setTimeout(() => { b.textContent = 'Copy'; }, 1800);
  }));

  document.querySelectorAll('#menu a').forEach((a) => a.addEventListener('click', () => $('#menu').hidePopover?.()));
})();
