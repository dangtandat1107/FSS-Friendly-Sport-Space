// FSS: widget Trợ lý AI tư vấn chọn môn. JavaScript thuần, không dùng thư viện.
// Server trả về HTML đã mã hóa sẵn (partial _ChatBotMessage); tin nhắn của người dùng chèn bằng textContent nên không có XSS.
(function () {
  'use strict';

  var fab = document.getElementById('fss-chat-fab');
  var panel = document.getElementById('fss-chat-panel');
  if (!fab || !panel) return;

  var body = document.getElementById('fss-chat-body');
  var tray = document.getElementById('fss-chat-chips');   // khay chip gợi ý, nằm giữa vùng tin nhắn và ô nhập
  var form = document.getElementById('fss-chat-form');
  var input = document.getElementById('fss-chat-text');
  var closeBtn = document.getElementById('fss-chat-close');
  var tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
  var urls = {
    widget: panel.getAttribute('data-widget-url'),
    send: panel.getAttribute('data-send-url'),
    onboard: panel.getAttribute('data-onboard-url'),
    sos: panel.getAttribute('data-sos-url'),
    feedback: panel.getAttribute('data-feedback-url'),
    injury: panel.getAttribute('data-injury-url'),
    comeback: panel.getAttribute('data-comeback-url'),
    nudge: panel.getAttribute('data-nudge-url')   // chỉ có khi đăng nhập bằng tài khoản Customer
  };
  var started = false;
  var busy = false;

  function scrollDown() { body.scrollTop = body.scrollHeight; }

  function openPanel(skipWelcome) {
    panel.classList.add('open');
    fab.setAttribute('aria-expanded', 'true');
    removeNudge();
    if (!started) { started = true; if (skipWelcome !== true) loadWelcome(); }   // chưa có tin nhắn: hiện lời chào và 5 chip gợi ý
    setTimeout(function () { input.focus(); }, 50);
  }
  function closePanel() {
    panel.classList.remove('open');
    fab.setAttribute('aria-expanded', 'false');
    fab.focus();
  }
  fab.addEventListener('click', function () { if (panel.classList.contains('open')) closePanel(); else openPanel(); });
  closeBtn.addEventListener('click', closePanel);
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && panel.classList.contains('open')) closePanel(); });

  function addUser(text) {
    var d = document.createElement('div');
    d.className = 'fss-chat-msg user';
    d.textContent = text;
    body.appendChild(d);
    scrollDown();
  }
  function addBotText(text) {
    var d = document.createElement('div');
    d.className = 'fss-chat-msg bot';
    d.textContent = text;
    body.appendChild(d);
    scrollDown();
  }
  function addHtml(html) {
    var wrap = document.createElement('div');
    wrap.innerHTML = html;
    // Chip gợi ý (Kind = chip) chuyển xuống khay sát ô nhập; nhóm trắc nghiệm vẫn nằm trong dòng tin nhắn
    var chips = wrap.querySelector('.fss-chat-group.is-chips');
    if (chips) { tray.innerHTML = ''; tray.appendChild(chips); tray.hidden = false; }
    while (wrap.firstChild) body.appendChild(wrap.firstChild);
    scrollDown();
  }
  function clearChips() { tray.innerHTML = ''; tray.hidden = true; }
  function typing() {
    var d = document.createElement('div');
    d.className = 'fss-chat-msg bot fss-chat-typing';
    d.setAttribute('aria-label', 'Trợ lý đang trả lời');
    d.innerHTML = '<span></span><span></span><span></span>';
    body.appendChild(d);
    scrollDown();
    return d;
  }
  // Khóa các nhóm nút cũ để không bấm lại câu trả lời đã qua
  function lockGroups() {
    clearChips();   // đã gửi gì đó thì chip cũ hết tác dụng; chip mới (nếu có) đến cùng câu trả lời của bot
    var btns = body.querySelectorAll('.fss-chat-group:not(.used) button, .fss-chat-sos:not([disabled])');
    for (var i = 0; i < btns.length; i++) btns[i].disabled = true;
    var groups = body.querySelectorAll('.fss-chat-group');
    for (var j = 0; j < groups.length; j++) groups[j].classList.add('used');
  }

  function request(method, url, data) {
    var opt = { method: method, credentials: 'same-origin' };
    if (method === 'POST') {
      var fd = new FormData();
      for (var k in data) if (Object.prototype.hasOwnProperty.call(data, k)) fd.append(k, data[k]);
      fd.append('__RequestVerificationToken', tokenInput ? tokenInput.value : '');
      opt.body = fd;
    }
    return fetch(url, opt).then(function (r) {
      if (r.redirected) throw new Error('auth');   // hết phiên đăng nhập: server chuyển sang trang đăng nhập
      if (!r.ok) throw new Error('http');
      return r.text();
    });
  }

  // Gửi một yêu cầu và hiện câu trả lời của bot (kèm chỉ báo "đang gõ")
  function run(method, url, data, userText) {
    if (busy) return;
    busy = true;
    lockGroups();
    if (userText) addUser(userText);
    var t = typing();
    request(method, url, data).then(function (html) {
      t.remove();
      addHtml(html);
    }).catch(function (err) {
      t.remove();
      addBotText(err && err.message === 'auth'
        ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại để tiếp tục.'
        : 'Xin lỗi, có lỗi xảy ra. Bạn thử lại sau nhé.');
    }).then(function () { busy = false; });
  }

  function loadWelcome() {
    request('GET', urls.widget).then(addHtml).catch(function () { addBotText('Xin chào! Bạn muốn mình giúp gì?'); });
  }

  function sendText(text) {
    text = (text || '').trim();
    if (!text) return;
    input.value = '';
    run('POST', urls.send, { message: text }, text);
  }

  form.addEventListener('submit', function (e) { e.preventDefault(); sendText(input.value); });

  // Chip nằm trong khay (ngoài vùng tin nhắn) nên cần một chỗ lắng nghe riêng
  tray.addEventListener('click', function (e) {
    var chip = e.target.closest('.fss-chat-chip');
    if (chip) sendText(chip.getAttribute('data-chip'));
  });

  // Một chỗ lắng nghe cho mọi nút sinh ra sau này (nút trả lời nhanh, nút SOS)
  body.addEventListener('click', function (e) {

    var quick = e.target.closest('.fss-chat-quick');
    if (quick) {
      run('POST', urls.onboard, { step: quick.getAttribute('data-step'), answer: quick.getAttribute('data-answer') }, quick.textContent.trim());
      return;
    }

    var sos = e.target.closest('.fss-chat-sos');
    if (sos) run('POST', urls.sos, { bookingId: sos.getAttribute('data-sos') }, 'Báo SOS khẩn cấp');
  });

  // ===== Vòng phản hồi sau buổi chơi (khối .fss-fb trong Views/Bookings/My) =====
  // Trả về {ok, status, data}; redirected nghĩa là hết phiên đăng nhập
  function postJson(url, data) {
    var fd = new FormData();
    for (var k in data) if (Object.prototype.hasOwnProperty.call(data, k)) fd.append(k, data[k]);
    fd.append('__RequestVerificationToken', tokenInput ? tokenInput.value : '');
    return fetch(url, { method: 'POST', body: fd, credentials: 'same-origin' }).then(function (r) {
      if (r.redirected) return { ok: false, data: { message: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.' } };
      return r.json().catch(function () { return {}; }).then(function (j) { return { ok: r.ok && j.ok !== false, data: j }; });
    });
  }

  function submitFeedback(btn) {
    var box = btn.closest('.fss-fb');
    var result = box.querySelector('.fss-fb-result');
    var buttons = box.querySelectorAll('.fss-fb-btn');
    for (var i = 0; i < buttons.length; i++) buttons[i].disabled = true;
    var level = btn.getAttribute('data-level');
    postJson(urls.feedback, { bookingId: box.getAttribute('data-booking'), level: level }).then(function (res) {
      if (!res.ok) {
        for (var j = 0; j < buttons.length; j++) buttons[j].disabled = false;   // cho chọn lại khi lỗi
        result.hidden = false; result.textContent = res.data.message || 'Chưa gửi được, bạn thử lại nhé.';
        return;
      }
      box.querySelector('.fss-fb-q').hidden = true;
      box.querySelector('.fss-fb-options').hidden = true;
      result.hidden = false;
      result.textContent = res.data.message;
      if (res.data.offerIncident) {   // 🤕: gợi ý báo sự cố y tế, nối với tính năng sự cố có sẵn
        var warn = document.createElement('div');
        warn.className = 'fss-fb-warn';
        warn.textContent = 'Nếu còn đau, hãy hỏi nhân viên sân. Bạn muốn báo sự cố y tế không?';
        var inc = document.createElement('button');
        inc.type = 'button'; inc.className = 'btn btn-sm btn-outline-danger fss-fb-incident'; inc.textContent = 'Báo sự cố y tế'; inc.prepend(window.fssIcon('alert', 15, 'me-1'));
        inc.setAttribute('data-booking', box.getAttribute('data-booking'));
        result.appendChild(warn); result.appendChild(inc);
      }
    });
  }

  function reportInjury(btn) {
    btn.disabled = true;
    postJson(urls.injury, { bookingId: btn.getAttribute('data-booking') }).then(function (res) {
      var holder = btn.parentNode;
      if (!res.ok) { btn.disabled = false; var e = document.createElement('div'); e.className = 'fss-fb-warn'; e.textContent = res.data.message || 'Chưa gửi được báo cáo.'; holder.appendChild(e); return; }
      holder.textContent = res.data.message + ' ';
      if (res.data.url) { var a = document.createElement('a'); a.href = res.data.url; a.textContent = 'Xem báo cáo'; holder.appendChild(a); }
    });
  }

  document.addEventListener('click', function (e) {
    var fb = e.target.closest('.fss-fb-btn');
    if (fb) { submitFeedback(fb); return; }
    var inc = e.target.closest('.fss-fb-incident');
    if (inc) reportInjury(inc);
  });

  // ===== Nhắc quay lại khi đứt chuỗi: chip nhỏ phía trên nút chat, kiểm tra tối đa một lần mỗi phiên =====
  var nudgeEl = null;
  function removeNudge() { if (nudgeEl) { nudgeEl.remove(); nudgeEl = null; } }

  function showNudge(text) {
    nudgeEl = document.createElement('div');
    nudgeEl.className = 'fss-chat-nudge';
    nudgeEl.setAttribute('role', 'status');
    var go = document.createElement('button');
    go.type = 'button'; go.className = 'fss-chat-nudge-text'; go.textContent = text;
    var x = document.createElement('button');
    x.type = 'button'; x.className = 'fss-chat-nudge-x'; x.setAttribute('aria-label', 'Đóng'); x.textContent = '×';
    go.addEventListener('click', function () {
      openPanel(true);   // bỏ lời chào, vào thẳng gợi ý
      run('POST', urls.comeback, {}, 'Gợi ý môn nhẹ để mình quay lại');
    });
    x.addEventListener('click', removeNudge);
    nudgeEl.appendChild(go); nudgeEl.appendChild(x);
    document.body.appendChild(nudgeEl);
  }

  if (urls.nudge) {
    var checked = null;
    try { checked = sessionStorage.getItem('fss-bot-nudge'); } catch (e) { checked = 'none'; }   // không dùng được sessionStorage thì thôi, không nhắc
    if (!checked) {
      fetch(urls.nudge, { credentials: 'same-origin' }).then(function (r) {
        if (r.redirected || !r.ok) throw new Error('skip');
        return r.json();
      }).then(function (j) {
        try { sessionStorage.setItem('fss-bot-nudge', j.show ? 'shown' : 'none'); } catch (e) { /* bỏ qua */ }
        if (j.show && !panel.classList.contains('open')) showNudge(j.text);
      }).catch(function () { /* nudge lỗi thì im lặng, không ảnh hưởng trang */ });
    }
  }
})();
