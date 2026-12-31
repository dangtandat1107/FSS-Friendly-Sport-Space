// FSS Pro: chuyển động và tiện ích giao diện. JavaScript thuần, không thư viện, không đụng luồng đặt sân hay thanh toán.
(function () {
  'use strict';
  var html = document.documentElement;
  var $$ = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };

  /* ---------- Thanh menu: đổ bóng khi cuộn, tô đậm mục đang mở, nút lên đầu trang ---------- */
  var nav = document.querySelector('.site-nav'), top = document.getElementById('pro-top');
  var ticking = false;
  function onScroll() {
    ticking = false;
    nav.classList.toggle('pro-stuck', window.scrollY > 8);
    top.hidden = window.scrollY < 700;
  }
  window.addEventListener('scroll', function () { if (!ticking) { ticking = true; requestAnimationFrame(onScroll); } }, { passive: true });
  onScroll();
  top.addEventListener('click', function () { window.scrollTo({ top: 0, behavior: 'smooth' }); });

  var path = location.pathname.toLowerCase().replace(/\/index$/, '');
  $$('.site-nav .navbar-nav a.nav-link').forEach(function (a) {
    if (a.pathname.toLowerCase().replace(/\/index$/, '') === path) a.setAttribute('aria-current', 'page');
  });

  /* ---------- Vạch tải khi chuyển trang ---------- */
  var bar = document.getElementById('pro-loading');
  document.addEventListener('click', function (e) {
    var a = e.target.closest('a[href]');
    if (!a || e.defaultPrevented || e.button || e.ctrlKey || e.metaKey || e.shiftKey || a.target || a.hasAttribute('download')) return;
    if (a.origin !== location.origin || (a.hash && a.pathname === location.pathname && a.search === location.search)) return;
    bar.classList.add('on');
  });
  document.addEventListener('submit', function (e) { if (!e.defaultPrevented && e.target.method !== 'dialog') bar.classList.add('on'); });
  window.addEventListener('pageshow', function () { bar.classList.remove('on'); });

  /* ---------- Đếm số ---------- */
  function countUp(el) {
    var target = parseInt(el.textContent.replace(/\D/g, ''), 10);
    if (!(target > 0)) return;
    var final = el.textContent, t0 = null;
    requestAnimationFrame(function step(t) {
      if (t0 === null) t0 = t;
      var k = Math.min(1, (t - t0) / 1100), v = Math.round(target * (1 - Math.pow(1 - k, 3)));
      el.textContent = k < 1 ? v.toLocaleString('vi-VN') : final;      // kết thúc luôn là đúng chuỗi server gửi
      if (k < 1) requestAnimationFrame(step);
    });
  }

  /* ---------- Hiện dần khi cuộn tới ---------- */
  if ('IntersectionObserver' in window) {
    html.classList.add('pro-js');
    var io = new IntersectionObserver(function (entries) {
      var n = 0;
      entries.forEach(function (en) {
        if (!en.isIntersecting) return;
        io.unobserve(en.target);
        if (en.target.hasAttribute('data-count')) { countUp(en.target); return; }
        en.target.style.setProperty('--d', Math.min(n++, 5));           // các thẻ cùng hàng hiện lần lượt
        en.target.classList.add('in');
        setTimeout(function () { en.target.classList.add('done'); }, 1200);   // trả lại transition gốc của thẻ (hover)
      });
    }, { rootMargin: '0px 0px -6% 0px' });
    $$('[data-rv], [data-count]').forEach(function (el) { io.observe(el); });
  }

  /* ---------- Khung chờ trong lúc ảnh sân đang tải ---------- */
  $$('.court-card .thumb').forEach(function (box) {
    var img = box.querySelector('img');
    if (!img || img.complete) return;
    box.classList.add('pro-wait');
    var done = function () { box.classList.remove('pro-wait'); };
    img.addEventListener('load', done); img.addEventListener('error', done);
  });

  /* ---------- Hero: đổi ảnh nền, chữ và hình động theo môn ---------- */
  var hero = document.getElementById('pro-hero');
  if (hero) {
    var slides = $$('.pro-slide', hero), dots = $$('.pro-dot', hero), word = document.getElementById('pro-word');
    var anim = document.getElementById('pro-anim'), pause = document.getElementById('pro-pause');
    var cur = 0, timer = null;
    // Máy đang bật "giảm chuyển động" thì hoạt cảnh đứng yên lúc mở trang. Bấm nút Tiếp tục là chạy, và trình duyệt nhớ lựa chọn đó cho lần sau
    var calm = window.matchMedia && matchMedia('(prefers-reduced-motion: reduce)').matches, saved = null;
    try { saved = localStorage.getItem('fss-hero'); } catch (e) { /* bị chặn thì dùng mặc định */ }
    var paused = calm && saved !== 'play';
    if (paused) {
      var note = document.createElement('span');
      note.className = 'pro-pause-note'; note.textContent = 'Máy đang bật giảm chuyển động. Bấm để chạy hình.';
      pause.after(note);
    }

    // Nhúng thẳng SVG vào trang (thay cho thẻ img) để hoạt cảnh chạy trên mọi trình duyệt và nút tạm dừng dừng được nó.
    // Shadow DOM giữ CSS trong SVG không lẫn ra ngoài. Không tải được thì ảnh <img> ban đầu vẫn còn.
    var stage = null, cache = {};
    var play = function (url) {
      anim.dataset.url = url;
      (cache[url] = cache[url] || fetch(url).then(function (r) { if (!r.ok) throw 0; return r.text(); })).then(function (svg) {
        if (anim.dataset.url !== url) return;                           // đã chuyển sang môn khác trong lúc tải
        if (!stage) {
          var box = document.createElement('div');
          box.className = 'pro-anim'; box.id = 'pro-anim'; box.setAttribute('aria-hidden', 'true'); box.dataset.url = url;
          stage = box.attachShadow({ mode: 'open' });
          anim.replaceWith(box); anim = box;
        }
        stage.innerHTML = '<style>:host{overflow:hidden}svg{display:block;width:100%;height:auto}:host(.paused) *{animation-play-state:paused!important}</style>' + svg;
        anim.classList.toggle('paused', paused);
      }).catch(function () {
        delete cache[url];
        if (anim.dataset.url !== url) return;
        // Tải SVG lỗi thì vẫn đổi đúng môn (dùng <img>), không để hoạt cảnh của môn trước nằm lại
        if (!stage) anim.src = url;
        else stage.innerHTML = '<style>img{display:block;width:100%;height:auto}</style><img src="' + url + '" alt="">';
      });
    };

    var show = function (i) {
      var s = slides[i];
      if (!s.style.backgroundImage) s.style.backgroundImage = "url('" + s.dataset.bg + "')";
      slides.forEach(function (x, k) { x.classList.toggle('on', k === i); });
      dots.forEach(function (d, k) {
        d.classList.toggle('on', k === i);
        document.getElementById(d.dataset.panel).hidden = k !== i;
      });
      word.textContent = dots[i].dataset.word;
      word.classList.remove('swap'); void word.offsetWidth; word.classList.add('swap');
      play(dots[i].dataset.anim);
      cur = i;
      var next = slides[(i + 1) % slides.length];                       // tải trước ảnh kế tiếp để không bị nháy
      if (!next.style.backgroundImage) { var pre = new Image(); pre.onload = function () { next.style.backgroundImage = "url('" + next.dataset.bg + "')"; }; pre.src = next.dataset.bg; }
    };
    var run = function () {
      clearInterval(timer);
      if (!paused) timer = setInterval(function () { if (!document.hidden) show((cur + 1) % slides.length); }, 6000);
      hero.classList.toggle('paused', paused); anim.classList.toggle('paused', paused);
      pause.setAttribute('aria-pressed', paused ? 'true' : 'false');
      var label = paused ? 'Tiếp tục hoạt cảnh' : 'Tạm dừng hoạt cảnh';
      pause.setAttribute('aria-label', label); pause.title = label;
      pause.firstElementChild.className = 'bi ' + (paused ? 'bi-play-fill' : 'bi-pause-fill');
    };
    dots.forEach(function (d, i) { d.addEventListener('click', function () { show(i); run(); }); });
    pause.addEventListener('click', function () {
      paused = !paused; run();
      if (note) { note.remove(); note = null; }
      if (calm) try { localStorage.setItem('fss-hero', paused ? 'pause' : 'play'); } catch (e) { /* không nhớ được thì thôi */ }
    });
    window.addEventListener('load', function () { play(dots[0].dataset.anim); run(); });
  }

  /* ---------- Tìm sân: sắp xếp tại chỗ ---------- */
  var sort = document.getElementById('pro-sort'), grid = document.getElementById('pro-courts');
  if (sort && grid) {
    var original = $$('[data-price]', grid);
    var apply = function () {
      var p = sort.value.split('-'), key = p[0], sign = p[1] === 'desc' ? -1 : 1;
      var list = original.slice();
      if (key) list.sort(function (a, b) { return sign * (a.dataset[key] - b.dataset[key]) || original.indexOf(a) - original.indexOf(b); });
      list.forEach(function (x) { grid.appendChild(x); });
    };
    sort.addEventListener('change', apply);
    window.addEventListener('pageshow', apply);                         // bấm Back: trình duyệt nhớ lựa chọn cũ thì sắp lại theo đó
  }

  /* ---------- Chi tiết sân trên điện thoại: thanh "Chọn giờ" ---------- */
  var book = document.getElementById('pro-bookbar'), goal = document.getElementById('chon-gio');
  if (book && goal && 'IntersectionObserver' in window)
    new IntersectionObserver(function (e) { book.hidden = e[0].isIntersecting || e[0].boundingClientRect.top < 0; }).observe(goal);
})();
