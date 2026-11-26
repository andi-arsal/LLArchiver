(function () {
  var KEY = 'llarchiver-lang';
  var buttons = document.querySelectorAll('.lang button');
  var os = detectOS();
  var currentLang = 'id';

  // ---------- deteksi sistem operasi ----------
  function detectOS() {
    var ua = navigator.userAgent || '';
    var uad = navigator.userAgentData;
    var m;

    if (/Windows Phone/i.test(ua)) return { name: 'Windows Phone', version: '', supported: false };
    if (/Android/i.test(ua)) {
      m = ua.match(/Android[ \/]?([\d.]+)/i);
      return { name: 'Android', version: m ? m[1] : '', supported: false, hi: true };
    }
    if (/iPhone|iPad|iPod/i.test(ua) || (/Macintosh/i.test(ua) && navigator.maxTouchPoints > 1)) {
      m = ua.match(/OS (\d+)[_.](\d+)(?:[_.](\d+))?/i);
      var v = m ? m[1] + '.' + m[2] + (m[3] ? '.' + m[3] : '') : '';
      return { name: /iPad/i.test(ua) || /Macintosh/i.test(ua) ? 'iPadOS' : 'iOS', version: v, supported: false };
    }
    if (/CrOS/i.test(ua)) return { name: 'ChromeOS', version: '', supported: false };
    if (/Windows/i.test(ua) || (uad && uad.platform === 'Windows')) return { name: 'Windows', version: '', supported: true };
    if (/Mac OS X|Macintosh/i.test(ua) || (uad && uad.platform === 'macOS')) {
      // UA macOS dibekukan di 10_15_7, jadi versi hanya diambil dari userAgentData (lihat refine)
      return { name: 'macOS', version: '', supported: false, hi: true };
    }
    if (/Linux|X11|Ubuntu|Fedora|Debian/i.test(ua)) return { name: 'Linux', version: '', supported: false };
    return { name: '', version: '', supported: /* tidak diketahui: tetap tampilkan unduhan */ true };
  }

  // versi yang lebih akurat (Chromium) lewat User-Agent Client Hints
  function refine() {
    var uad = navigator.userAgentData;
    if (!os.hi || !uad || !uad.getHighEntropyValues) return;
    uad.getHighEntropyValues(['platformVersion']).then(function (r) {
      var v = r && r.platformVersion;
      if (!v) return;
      if (os.name === 'Android') os.version = v.replace(/(\.0)+$/, '') || v;
      else if (os.name === 'macOS') os.version = v;
      renderOS();
    }).catch(function () {});
  }

  function renderOS() {
    var box = document.getElementById('download-box');
    var warn = document.getElementById('unsupported');
    var line = document.getElementById('os-line');
    if (!box || !warn || !line) return;
    box.hidden = !os.supported;
    warn.hidden = os.supported;
    if (os.supported) return;
    if (os.version) {
      line.textContent = currentLang === 'id'
        ? 'Anda menggunakan sistem operasi ' + os.name + ' versi ' + os.version + '.'
        : 'You are using ' + os.name + ' version ' + os.version + '.';
    } else {
      line.textContent = currentLang === 'id'
        ? 'Anda menggunakan sistem operasi ' + os.name + '.'
        : 'You are using the ' + os.name + ' operating system.';
    }
  }

  // ---------- bahasa ----------
  function set(lang) {
    currentLang = lang;
    document.documentElement.lang = lang;
    document.querySelectorAll('[data-id]').forEach(function (el) {
      el.textContent = el.getAttribute('data-' + lang);
    });
    buttons.forEach(function (b) {
      b.setAttribute('aria-pressed', String(b.dataset.lang === lang));
    });
    document.title = lang === 'id' ? 'LLArchiver — Unduh' : 'LLArchiver — Download';
    var size = document.getElementById('size');
    if (size) size.textContent = lang === 'id' ? '1,2 MB' : '1.2 MB';
    renderOS();
    try { localStorage.setItem(KEY, lang); } catch (e) {}
  }

  var lang = 'id';
  try { lang = localStorage.getItem(KEY) || ''; } catch (e) {}
  if (lang !== 'id' && lang !== 'en') {
    lang = (navigator.language || 'id').toLowerCase().indexOf('id') === 0 ? 'id' : 'en';
  }
  buttons.forEach(function (b) {
    b.addEventListener('click', function () { set(b.dataset.lang); });
  });
  set(lang);
  refine();

  // tahun hak cipta otomatis
  var year = document.getElementById('year');
  if (year) year.textContent = new Date().getFullYear();
})();
