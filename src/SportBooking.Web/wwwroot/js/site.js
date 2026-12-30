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

  // Icon SVG cho nội dung do JavaScript tạo, cùng bộ với partial _Icon.cshtml. Màu theo chữ xung quanh (currentColor)
  window.fssIcon = function (name, size, cls) {
    var ns = 'http://www.w3.org/2000/svg', s = document.createElementNS(ns, 'svg'), u = document.createElementNS(ns, 'use');
    s.setAttribute('class', 'ico' + (cls ? ' ' + cls : '')); s.setAttribute('viewBox', '0 0 24 24');
    s.setAttribute('width', size || 18); s.setAttribute('height', size || 18); s.setAttribute('aria-hidden', 'true');
    u.setAttribute('href', '/images/icons/' + name + '.svg#i');
    s.appendChild(u);
    return s;
  };

  // href (không bắt buộc): bấm vào toast thì mở trang đó thay vì chỉ đóng. icon (không bắt buộc): tên icon ở đầu dòng
  window.showToast = function (message, ms, href, icon) {
    var host = document.getElementById('toast-root');
    if (!host || !message) return;

    var toast = document.createElement('div');
    toast.className = 'fss-toast';
    toast.setAttribute('role', 'status');
    toast.textContent = message;          // textContent: không chèn HTML, an toàn với nội dung bất kỳ
    if (icon) toast.prepend(window.fssIcon(icon, 18, 'me-2'));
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
            window.showToast(it.text, 15000, it.url, 'alert');   // sự cố khẩn thì giữ lâu hơn 4 giây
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
            window.showToast(it.text, 8000, it.url, 'star');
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
            window.showToast(it.text, 8000, it.url, 'calendar');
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
  if (data) {
    var text = data.getAttribute('data-message');
    window.showToast(text, 0, null, /^[A-ZÀ-Ỹ]/.test(text) ? 'check' : null);   // toast huy hiệu, chuỗi tập đã có hình riêng ở đầu câu thì thôi
  }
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

/* ---------- Chuông thông báo ----------
   Mỗi 5 giây hỏi server số tin chưa đọc. Mọi tab, mọi trình duyệt cùng đọc một database (volume sqldata) nên khách đặt sân ở tab A
   thì chuông của chủ sân ở tab B tự rung sau tối đa 5 giây. Không cần SignalR hay thư viện push. */
(function () {
  'use strict';
  var root = document.getElementById('notif');
  if (!root) return;                                   // chưa đăng nhập: layout không vẽ chuông

  var POLL_MS = 5000;
  var bell = document.getElementById('notif-bell');
  var badge = bell.querySelector('.notif-badge');
  var panel = document.getElementById('notif-dropdown');
  var list = document.getElementById('notif-list');
  var live = document.getElementById('notif-live');
  var nav = root.closest('.site-nav');
  var token = root.querySelector('input[name="__RequestVerificationToken"]').value;
  var KEY = 'fss-notif-' + root.dataset.user;          // số lần trước, giữ qua các lần chuyển trang trong cùng tab
  var last = null, timer = null, shakeTimer = null, seq = 0;
  try { var saved = sessionStorage.getItem(KEY); if (saved !== null) last = +saved; } catch (e) { }

  function request(url, method) {
    var h = { 'Accept': 'application/json', 'X-Requested-With': 'XMLHttpRequest' };   // có header này thì hết phiên trả 401 thay vì chuyển sang trang đăng nhập
    if (method === 'POST') h['RequestVerificationToken'] = token;
    return fetch(url, { method: method || 'GET', credentials: 'same-origin', headers: h, keepalive: method === 'POST' }).then(function (r) {
      if (r.status === 401 && timer) { clearInterval(timer); timer = null; }          // đã đăng xuất ở tab khác: ngừng hỏi
      if (!r.ok) throw new Error('HTTP ' + r.status);
      return r.json();
    });
  }

  function setCount(n) {
    var grew = last !== null && n > last;
    badge.textContent = n > 99 ? '99+' : n;
    badge.hidden = n === 0;
    nav.classList.toggle('has-unread', n > 0);
    bell.setAttribute('aria-label', n > 0 ? 'Thông báo, ' + n + ' tin chưa đọc' : 'Thông báo');
    if (grew) {
      clearTimeout(shakeTimer);
      bell.classList.remove('shake'); void bell.offsetWidth; bell.classList.add('shake');
      shakeTimer = setTimeout(function () { bell.classList.remove('shake'); }, 1000);
      live.textContent = 'Bạn có ' + n + ' thông báo chưa đọc';
    }
    last = n;
    try { sessionStorage.setItem(KEY, n); } catch (e) { }
    return grew;
  }

  function poll() {
    var mine = ++seq;                                  // bỏ câu trả lời cũ về muộn (ví dụ vừa bấm "Đọc tất cả")
    return request(root.dataset.countUrl).then(function (d) {
      if (mine !== seq) return;
      if (setCount(d.count) && !panel.hidden) load();
    }).catch(function () { /* mất mạng tạm thời: lần sau thử lại */ });
  }

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;            // textContent: nội dung do khách nhập không thể chèn HTML
    return e;
  }

  function row(n) {
    var li = el('li'), a = el('a', 'notif-item js-notif ' + n.css + (n.isRead ? '' : ' unread'));
    a.href = n.linkUrl || root.querySelector('.notif-foot').getAttribute('href');
    a.dataset.id = n.id;
    if (!n.linkUrl) a.dataset.stay = '1';
    a.appendChild(el('span', 'notif-ico')).appendChild(window.fssIcon(n.icon, 20));
    var body = a.appendChild(el('span', 'notif-body'));
    body.appendChild(el('span', 'notif-title', n.title));
    body.appendChild(el('span', 'notif-msg', n.message));
    body.appendChild(el('span', 'notif-time', n.timeAgo));
    if (!n.isRead) body.appendChild(el('span', 'visually-hidden', 'Chưa đọc'));
    li.appendChild(a);
    return li;
  }

  function note(text, img) {
    var li = el('li', 'notif-empty');
    if (img) { var i = el('img'); i.src = '/images/anim/empty-bell.svg'; i.alt = ''; li.appendChild(i); }
    li.appendChild(document.createTextNode(text));
    list.replaceChildren(li);
  }

  function load() {
    if (!list.querySelector('.js-notif')) list.replaceChildren(el('li', 'notif-skel'), el('li', 'notif-skel'), el('li', 'notif-skel'));
    return request(root.dataset.listUrl).then(function (d) {
      if (d.items.length) list.replaceChildren.apply(list, d.items.map(row));
      else note('Bạn chưa có thông báo nào.', true);
    }).catch(function () { note('Chưa tải được thông báo. Đóng rồi mở lại chuông để thử lần nữa.'); });
  }

  function toggle(open) {
    panel.hidden = !open;
    bell.setAttribute('aria-expanded', open ? 'true' : 'false');
    if (open) load();
  }

  bell.addEventListener('click', function () { toggle(panel.hidden); });
  document.addEventListener('click', function (e) { if (!panel.hidden && !root.contains(e.target)) toggle(false); });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && !panel.hidden) { toggle(false); bell.focus(); } });

  // Bấm một tin (dropdown và trang Inbox): đánh dấu đã đọc rồi mới chuyển trang. Ctrl/chuột giữa vẫn mở tab mới như liên kết thường
  function markRead(a) {
    if (!a.classList.contains('unread')) return Promise.resolve();
    document.querySelectorAll('.js-notif[data-id="' + a.dataset.id + '"]').forEach(function (x) { x.classList.remove('unread'); });
    seq++;
    if (last > 0) setCount(last - 1);
    return request(root.dataset.readUrl.replace(/0$/, a.dataset.id), 'POST').then(poll, poll);
  }
  document.addEventListener('click', function (e) {
    var a = e.target.closest('.js-notif');
    if (!a) return;
    if (e.ctrlKey || e.metaKey || e.shiftKey) { markRead(a); return; }
    e.preventDefault();
    var done = markRead(a);
    if (!a.dataset.stay) done.then(function () { window.location.href = a.href; });
  });
  document.addEventListener('auxclick', function (e) { var a = e.button === 1 && e.target.closest('.js-notif'); if (a) markRead(a); });

  document.querySelectorAll('.js-notif-readall').forEach(function (b) {
    b.addEventListener('click', function () {
      b.disabled = true;
      seq++;
      request(root.dataset.readallUrl, 'POST').then(function () {
        document.querySelectorAll('.js-notif.unread').forEach(function (x) { x.classList.remove('unread'); });
        setCount(0);
      }).catch(function () { window.showToast('Chưa đánh dấu được, vui lòng thử lại.'); }).then(function () { b.disabled = false; });
    });
  });

  poll();
  timer = setInterval(poll, POLL_MS);
  document.addEventListener('visibilitychange', function () { if (!document.hidden && timer) poll(); });   // quay lại tab thì cập nhật ngay, không chờ hết 5 giây
})();
