// FSS: giao diện sáng/tối và thông báo nhanh (toast). JavaScript thuần, không dùng thư viện.
(function () {
  'use strict';

  /* ---------- Dark mode ---------- */
  var KEY = 'fss-theme';
  var root = document.documentElement;
  var btn = document.getElementById('theme-toggle');

  function isDark() { return root.getAttribute('data-bs-theme') === 'dark'; }

  function sync() {
    if (!btn) return;
    var dark = isDark();
    var label = dark ? 'Chuyển sang giao diện sáng' : 'Chuyển sang giao diện tối';
    btn.setAttribute('aria-pressed', dark ? 'true' : 'false');
    btn.setAttribute('aria-label', label);
    btn.title = label;
  }

  function apply(dark) {
    if (dark) root.setAttribute('data-bs-theme', 'dark');
    else root.removeAttribute('data-bs-theme');
    sync();
  }

  if (btn) {
    btn.addEventListener('click', function () {
      apply(!isDark());
      try { localStorage.setItem(KEY, isDark() ? 'dark' : 'light'); } catch (e) { /* trình duyệt chặn lưu trữ: vẫn đổi giao diện cho lần xem này */ }
    });
  }
  // Mở nhiều tab: đổi ở tab này thì tab kia đổi theo
  window.addEventListener('storage', function (e) { if (e.key === KEY) apply(e.newValue === 'dark'); });
  sync();

  /* ---------- Toast ---------- */
  var TOAST_MS = 4000;

  var toastRoot = document.getElementById('toast-root');

  // href (không bắt buộc): bấm vào toast thì mở trang đó thay vì chỉ đóng
  window.showToast = function (message, ms, href) {
    var host = document.getElementById('toast-root');
    if (!host || !message) return;

    var toast = document.createElement('div');
    toast.className = 'fss-toast';
    toast.setAttribute('role', 'status');
    toast.textContent = message;          // textContent: không chèn HTML, an toàn với nội dung bất kỳ
    toast.title = href ? 'Bấm để xem' : 'Bấm để đóng';
    host.appendChild(toast);
    requestAnimationFrame(function () { toast.classList.add('show'); });

    var closed = false;
    function close() {
      if (closed) return;
      closed = true;
      toast.classList.remove('show');
      setTimeout(function () { toast.remove(); }, 300);   // chờ hiệu ứng mờ dần
    }
    toast.addEventListener('click', function () { if (href) window.location.href = href; else close(); });
    setTimeout(close, ms || TOAST_MS);
  };

  // Nhân viên, chủ sân, Admin: cứ 15 giây hỏi server có sự cố mới không và hiện toast (không cần thư viện thời gian thực)
  var pollUrl = toastRoot && toastRoot.getAttribute('data-incident-poll');
  if (pollUrl) {
    var SEEN_KEY = 'fss-incident-seen';
    var seen = [];
    try { seen = JSON.parse(sessionStorage.getItem(SEEN_KEY) || '[]'); } catch (e) { seen = []; }
    var poll = function () {
      fetch(pollUrl, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
        .then(function (r) { return r.ok ? r.json() : []; })
        .then(function (items) {
          items.forEach(function (it) {
            if (seen.indexOf(it.id) !== -1) return;     // mỗi sự cố chỉ báo một lần trong một phiên làm việc
            seen.push(it.id);
            window.showToast(it.text, 15000, it.url);   // sự cố khẩn thì giữ lâu hơn 4 giây
          });
          seen = seen.slice(-50);
          try { sessionStorage.setItem(SEEN_KEY, JSON.stringify(seen)); } catch (e) { }
        })
        .catch(function () { /* mất mạng tạm thời: lần sau thử lại */ });
    };
    poll();
    setInterval(poll, 15000);
  }

  // Chủ sân, nhân viên: cứ 15 giây hỏi server có đánh giá mới cho sân của mình không và hiện toast (bấm vào để xem danh sách)
  var reviewUrl = toastRoot && toastRoot.getAttribute('data-review-poll');
  if (reviewUrl) {
    var REVIEW_SEEN_KEY = 'fss-review-seen';
    var reviewSeen = [];
    try { reviewSeen = JSON.parse(sessionStorage.getItem(REVIEW_SEEN_KEY) || '[]'); } catch (e) { reviewSeen = []; }
    var pollReviews = function () {
      fetch(reviewUrl, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
        .then(function (r) { return r.ok ? r.json() : []; })
        .then(function (items) {
          items.forEach(function (it) {
            if (reviewSeen.indexOf(it.id) !== -1) return;   // mỗi đánh giá chỉ báo một lần trong một phiên làm việc
            reviewSeen.push(it.id);
            window.showToast(it.text, 8000, it.url);
          });
          reviewSeen = reviewSeen.slice(-50);
          try { sessionStorage.setItem(REVIEW_SEEN_KEY, JSON.stringify(reviewSeen)); } catch (e) { }
        })
        .catch(function () { /* mất mạng tạm thời: lần sau thử lại */ });
    };
    pollReviews();
    setInterval(pollReviews, 15000);
  }

  // Chủ sân: cứ 15 giây hỏi server có lịch mới được đặt và thanh toán không và hiện toast (bấm vào để mở trang Quản lý đặt sân)
  var bookingUrl = toastRoot && toastRoot.getAttribute('data-booking-poll');
  if (bookingUrl) {
    var BOOKING_SEEN_KEY = 'fss-booking-seen';
    var bookingSeen = [];
    try { bookingSeen = JSON.parse(sessionStorage.getItem(BOOKING_SEEN_KEY) || '[]'); } catch (e) { bookingSeen = []; }
    var pollBookings = function () {
      fetch(bookingUrl, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
        .then(function (r) { return r.ok ? r.json() : []; })
        .then(function (items) {
          items.forEach(function (it) {
            if (bookingSeen.indexOf(it.id) !== -1) return;   // mỗi giao dịch chỉ báo một lần trong một phiên làm việc
            bookingSeen.push(it.id);
            window.showToast(it.text, 8000, it.url);
          });
          bookingSeen = bookingSeen.slice(-50);
          try { sessionStorage.setItem(BOOKING_SEEN_KEY, JSON.stringify(bookingSeen)); } catch (e) { }
        })
        .catch(function () { /* mất mạng tạm thời: lần sau thử lại */ });
    };
    pollBookings();
    setInterval(pollBookings, 15000);
  }

  /* ---------- Đồng hồ đếm ngược SLA ---------- */
  // Server gửi số giây còn lại (không gửi giờ tuyệt đối) nên không bị lệch múi giờ giữa server và trình duyệt
  var slaEls = document.querySelectorAll('[data-sla]');
  if (slaEls.length) {
    var t0 = Date.now();
    var fmt = function (sec) {
      if (sec <= 0) return 'Quá hạn';
      var h = Math.floor(sec / 3600), m = Math.floor((sec % 3600) / 60), s = sec % 60;
      return (h > 0 ? h + ':' : '') + String(m).padStart(2, '0') + ':' + String(s).padStart(2, '0');
    };
    var tick = function () {
      var elapsed = Math.floor((Date.now() - t0) / 1000);
      slaEls.forEach(function (el) {
        var left = parseInt(el.getAttribute('data-sla'), 10) - elapsed;
        el.textContent = fmt(left);
        el.classList.toggle('text-danger', left <= 300);   // còn dưới 5 phút thì chuyển đỏ
      });
    };
    tick();
    setInterval(tick, 1000);
  }

  // Server đặt thông báo qua TempData["Toast"]
  var data = document.getElementById('toast-data');
  if (data) window.showToast(data.getAttribute('data-message'));
})();

/* Sân yêu thích: toggle bằng fetch, không tải lại trang. Lỗi thì gửi form như bình thường */
(function () {
  'use strict';
  document.addEventListener('submit', function (e) {
    var form = e.target.closest('.js-fav');
    if (!form) return;
    e.preventDefault();
    var btn = form.querySelector('button');
    if (btn.disabled) return;
    btn.disabled = true;
    // getAttribute vì form có thể có ô tên trùng thuộc tính; FormData gửi kèm token chống CSRF
    fetch(form.getAttribute('action'), { method: 'POST', body: new FormData(form), headers: { 'X-Requested-With': 'fetch' } })
      .then(function (r) { if (!r.ok || r.redirected) throw new Error(); return r.json(); })
      .then(function (d) {
        btn.disabled = false;
        btn.setAttribute('aria-pressed', d.liked ? 'true' : 'false');
        btn.querySelector('i').className = 'bi ' + (d.liked ? 'bi-heart-fill' : 'bi-heart');
        var item = form.closest('[data-fav-item]');   // chỉ có ở trang /Favorites
        if (!d.liked && item) {
          item.remove();
          if (!document.querySelector('[data-fav-item]')) location.reload();
        }
      })
      .catch(function () { form.submit(); });
  });
})();
