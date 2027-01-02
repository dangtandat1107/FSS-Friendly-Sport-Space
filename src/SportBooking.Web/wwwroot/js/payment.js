// Trang thanh toán: đồng hồ giữ chỗ 15 phút, ô nhập mã giao dịch và hộp ăn mừng sau khi hệ thống tự xác nhận.
// Chỉ dùng JavaScript thuần. Pháo giấy dùng canvas-confetti 1.6.0 đặt sẵn trong wwwroot/lib (không cần mạng).
(function () {
  'use strict';

  // ---------- 1. Đồng hồ đếm ngược ----------
  // Máy chủ cho biết còn bao nhiêu giây (data-hold-left), ở đây chỉ đếm tiếp nên không phụ thuộc giờ của máy khách
  document.querySelectorAll('[data-hold-left]').forEach(function (box) {
    var left0 = Number(box.dataset.holdLeft) || 0;
    var total = Number(box.dataset.holdTotal) || 900;
    var warn = Number(box.dataset.holdWarn) || 300;
    var timeEl = box.querySelector('[data-hold-time]');
    var barEl = box.querySelector('[data-hold-bar]');
    var noteEl = box.querySelector('[data-hold-note]');
    var overEl = box.querySelector('[data-hold-over]');
    var started = Date.now();
    var state = left0 <= 0 ? 'over' : left0 <= warn ? 'warn' : 'ok';
    var timer = null;

    function two(n) { return (n < 10 ? '0' : '') + n; }

    function lock() {
      // Hết giờ: khóa ô nhập và nút gửi, hiện lối đặt lại
      document.querySelectorAll('[data-hold-lock]').forEach(function (el) { el.disabled = true; });
      if (overEl) overEl.hidden = false;
    }

    function tick() {
      var left = Math.max(0, left0 - Math.floor((Date.now() - started) / 1000));
      if (timeEl) timeEl.textContent = two(Math.floor(left / 60)) + ':' + two(left % 60);
      if (barEl) barEl.style.width = (left * 100 / total).toFixed(1) + '%';

      var next = left <= 0 ? 'over' : left <= warn ? 'warn' : 'ok';
      if (next !== state) {
        state = next;
        box.classList.toggle('is-warn', next !== 'ok');
        box.classList.toggle('is-over', next === 'over');
        if (noteEl) noteEl.textContent = next === 'over' ? noteEl.dataset.noteOver : noteEl.dataset.noteWarn;   // aria-live đọc lên một lần khi đổi trạng thái
        if (next === 'over') lock();
      }
      if (left <= 0 && timer) { clearInterval(timer); timer = null; }
    }

    if (state === 'over') lock();
    else { timer = setInterval(tick, 250); tick(); }
  });

  // ---------- 2. Ô nhập mã giao dịch ----------
  document.querySelectorAll('[data-txn-form]').forEach(function (form) {
    var input = form.querySelector('[name="transactionCode"]');
    var err = form.querySelector('[data-txn-err]');
    var btn = form.querySelector('button');
    if (!input || !btn) return;
    var label = btn.textContent;

    // Cùng quy tắc với TransactionCodes.Check ở máy chủ: 6-50 ký tự, chữ không dấu và số, có ít nhất một chữ số
    function valid() {
      var v = input.value.replace(/\s+/g, '').toUpperCase();
      return v.length >= 6 && v.length <= 50 && /^[A-Z0-9][A-Z0-9._\/-]*$/.test(v) && /\d/.test(v);
    }

    input.addEventListener('input', function () { input.classList.remove('is-invalid'); });
    form.addEventListener('submit', function (e) {
      if (!valid()) {
        e.preventDefault();
        if (err) err.textContent = err.dataset.default;
        input.classList.add('is-invalid');
        input.focus();
        return;
      }
      if (form.dataset.sent) { e.preventDefault(); return; }   // chặn bấm 2 lần
      form.dataset.sent = '1';
      btn.textContent = btn.dataset.busy || label;
    });
    // Bấm Back quay lại trang: cho gửi lại
    window.addEventListener('pageshow', function () { delete form.dataset.sent; btn.textContent = label; });
  });

  // ---------- 3. Pháo giấy ----------
  // Máy bật "giảm chuyển động" thì không tự bắn, trừ khi người dùng đã bấm chạy hoạt cảnh ở trang chủ (lựa chọn lưu trong fss-hero)
  var calm = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var saved = null;
  try { saved = localStorage.getItem('fss-hero'); } catch (e) { /* bị chặn thì dùng mặc định */ }
  var autoPlay = !calm || saved === 'play';
  var burst = null;

  function stopConfetti() {
    if (burst) { clearInterval(burst); burst = null; }
  }

  function fireConfetti() {
    if (typeof window.confetti !== 'function') return false;   // thiếu file thư viện thì chỉ bỏ pháo giấy, trang vẫn dùng được
    stopConfetti();
    var css = getComputedStyle(document.documentElement);
    var colors = ['--brand', '--lime'].map(function (v) { return css.getPropertyValue(v).trim(); }).filter(Boolean)
      .concat(['#ffffff', '#f59e0b', '#38bdf8']);
    var base = { colors: colors, zIndex: 2100, disableForReducedMotion: false };   // đã tự xét giảm chuyển động ở trên
    var until = Date.now() + 3000;   // chạy 3 giây

    window.confetti(Object.assign({ particleCount: 110, spread: 85, startVelocity: 48, origin: { y: 0.62 } }, base));
    burst = setInterval(function () {
      if (Date.now() > until) { stopConfetti(); return; }
      window.confetti(Object.assign({ particleCount: 8, angle: 60, spread: 58, origin: { x: 0, y: 0.72 } }, base));
      window.confetti(Object.assign({ particleCount: 8, angle: 120, spread: 58, origin: { x: 1, y: 0.72 } }, base));
    }, 170);
    return true;
  }

  // Trang khác (ví dụ chi tiết sự kiện) chỉ cần đặt một thẻ data-confetti để bắn một lần
  if (document.querySelector('[data-confetti]') && autoPlay) fireConfetti();

  // ---------- 4. Hộp ăn mừng ----------
  var paid = document.querySelector('[data-paid]');
  if (!paid) return;
  var card = paid.querySelector('[data-paid-card]');
  var replay = paid.querySelector('[data-paid-replay]');

  function close() {
    stopConfetti();
    if (typeof window.confetti === 'function' && window.confetti.reset) window.confetti.reset();
    paid.hidden = true;
    document.body.classList.remove('fss-paid-open');
    document.removeEventListener('keydown', onKey);
    var main = document.querySelector('main a.btn, main .btn');
    if (main) main.focus();   // trả tiêu điểm về nút đầu tiên của biên nhận
  }

  function onKey(e) {
    if (e.key === 'Escape') { close(); return; }
    if (e.key !== 'Tab') return;
    // Giữ phím Tab ở trong hộp khi hộp đang mở
    var items = Array.prototype.filter.call(card.querySelectorAll('a[href], button'), function (el) { return !el.hidden && !el.disabled; });
    if (!items.length) return;
    var first = items[0], last = items[items.length - 1];
    if (e.shiftKey && (document.activeElement === first || document.activeElement === card)) { e.preventDefault(); last.focus(); }
    else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
  }

  paid.addEventListener('click', function (e) {
    if (e.target === paid || e.target.closest('[data-paid-close]')) close();   // bấm ra ngoài hoặc nút X
  });
  document.addEventListener('keydown', onKey);
  document.body.classList.add('fss-paid-open');
  if (card) card.focus();

  if (replay) {
    replay.hidden = autoPlay;   // máy giảm chuyển động: để người dùng tự bấm nếu muốn xem
    replay.addEventListener('click', fireConfetti);
  }
  if (autoPlay) fireConfetti();
})();
