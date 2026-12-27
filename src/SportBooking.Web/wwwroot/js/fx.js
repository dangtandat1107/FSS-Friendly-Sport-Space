// Hiệu ứng giao diện. Chỉ thêm/bớt class, không can thiệp dữ liệu hay luồng đặt sân.
// Phải nạp SAU order-drinks.js để lúc này hộp thoại đã được điền danh sách "Số slot".
(function () {
  'use strict';

  /* ---------- Phản hồi khi bấm thẻ sân, thẻ môn ---------- */
  document.querySelectorAll('.court-card, .sport-tile').forEach(function (card) {
    card.addEventListener('pointerdown', function () {
      card.classList.remove('fx-tap');
      void card.offsetWidth;               // để hiệu ứng chạy lại khi bấm liên tiếp
      card.classList.add('fx-tap');
    });
  });

  /* ---------- Làm nổi các ô giờ đang chọn ---------- */
  var dlg = document.getElementById('book-dialog');
  var hours = document.getElementById('bk-hours');
  var first = null;                        // ô khách vừa bấm
  var chips = null;

  function clearPicked() {
    document.querySelectorAll('.cal-picked').forEach(function (c) { c.classList.remove('cal-picked'); });
    if (chips) chips.textContent = '';
  }

  function paint() {
    clearPicked();
    if (!first) return;
    var n = +hours.value || 1;
    var slot = first.closest('.cal-slot');
    for (var i = 0; i < n && slot; i++, slot = slot.nextElementSibling) {
      var cell = slot.querySelector('button.cal-free');
      if (!cell) break;
      cell.style.setProperty('--i', i);
      cell.classList.add('cal-picked');
      var chip = document.createElement('span');
      chip.style.setProperty('--i', i);
      chip.textContent = slot.querySelector('.cal-time').textContent;
      chips.appendChild(chip);
    }
  }

  if (dlg && hours) {
    chips = document.createElement('div');
    chips.className = 'fx-picked';
    document.getElementById('bk-slotinfo').after(chips);
    document.querySelectorAll('.cal-grid button.cal-free').forEach(function (btn) {
      btn.addEventListener('click', function () { first = btn; paint(); });
    });
    hours.addEventListener('change', paint);
    dlg.addEventListener('close', function () { first = null; clearPicked(); });
  }

  /* ---------- Vòng xoay khi gửi form tìm sân / đặt sân ---------- */
  document.addEventListener('submit', function (e) {
    var b = e.submitter;
    if (!e.defaultPrevented && b && b.matches('.pill-btn, #bk-skip, #bk-add')) b.classList.add('fx-loading');
  });
  function stopSpinners() {
    document.querySelectorAll('.fx-loading').forEach(function (b) { b.classList.remove('fx-loading'); });
  }
  window.addEventListener('pageshow', stopSpinners);   // bấm Back thì trang lấy từ bộ nhớ đệm
  if (dlg) dlg.addEventListener('close', stopSpinners);

  /* ---------- Mẹo chơi: kéo bằng chuột (cảm ứng đã cuộn sẵn) ---------- */
  var track = document.querySelector('.tips-track');
  if (track) {
    var startX = 0, startLeft = 0, down = false;
    track.addEventListener('pointerdown', function (e) {
      if (e.pointerType !== 'mouse' || e.button !== 0 || e.target.closest('a')) return;
      down = true; startX = e.clientX; startLeft = track.scrollLeft;
      track.classList.add('dragging'); track.setPointerCapture(e.pointerId);
    });
    track.addEventListener('pointermove', function (e) { if (down) track.scrollLeft = startLeft - (e.clientX - startX); });
    ['pointerup', 'pointercancel'].forEach(function (t) {
      track.addEventListener(t, function () { down = false; track.classList.remove('dragging'); });
    });
    document.querySelectorAll('[data-tips]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var smooth = !window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        track.scrollBy({ left: +btn.dataset.tips * 310, behavior: smooth ? 'smooth' : 'auto' });
      });
    });
  }
})();
