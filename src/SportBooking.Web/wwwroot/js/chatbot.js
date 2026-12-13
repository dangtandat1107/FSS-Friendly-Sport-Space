// FSS: widget Trợ lý AI tư vấn chọn môn. JavaScript thuần, không dùng thư viện.
// Server trả về HTML đã mã hóa sẵn (partial _ChatBotMessage); tin nhắn của người dùng chèn bằng textContent nên không có XSS.
(function () {
  'use strict';

  var fab = document.getElementById('fss-chat-fab');
  var panel = document.getElementById('fss-chat-panel');
  if (!fab || !panel) return;

  var body = document.getElementById('fss-chat-body');
  var form = document.getElementById('fss-chat-form');
  var input = document.getElementById('fss-chat-text');
  var closeBtn = document.getElementById('fss-chat-close');
  var tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
  var urls = {
    widget: panel.getAttribute('data-widget-url'),
    send: panel.getAttribute('data-send-url'),
    onboard: panel.getAttribute('data-onboard-url'),
    sos: panel.getAttribute('data-sos-url')
  };
  var started = false;
  var busy = false;

  function scrollDown() { body.scrollTop = body.scrollHeight; }

  function openPanel() {
    panel.classList.add('open');
    fab.setAttribute('aria-expanded', 'true');
    if (!started) { started = true; loadWelcome(); }   // chưa có tin nhắn: hiện lời chào và 5 chip gợi ý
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
    while (wrap.firstChild) body.appendChild(wrap.firstChild);
    scrollDown();
  }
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

  // Một chỗ lắng nghe cho mọi nút sinh ra sau này (chip, nút quiz, nút SOS)
  body.addEventListener('click', function (e) {
    var chip = e.target.closest('.fss-chat-chip');
    if (chip) { sendText(chip.getAttribute('data-chip')); return; }

    var quick = e.target.closest('.fss-chat-quick');
    if (quick) {
      run('POST', urls.onboard, { step: quick.getAttribute('data-step'), answer: quick.getAttribute('data-answer') }, quick.textContent.trim());
      return;
    }

    var sos = e.target.closest('.fss-chat-sos');
    if (sos) run('POST', urls.sos, { bookingId: sos.getAttribute('data-sos') }, '🚨 Báo SOS khẩn cấp');
  });
})();
