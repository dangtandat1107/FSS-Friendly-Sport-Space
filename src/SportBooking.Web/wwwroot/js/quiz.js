// "Thử tài": quiz kiến thức thể thao. Điểm chỉ nằm trong biến JS, không gửi lên server, không lưu CSDL.
(function () {
  'use strict';
  var dlg = document.getElementById('quiz-dialog');
  var openBtn = document.getElementById('quiz-open');
  if (!dlg || !openBtn) return;
  var body = document.getElementById('quiz-body');

  // Mỗi câu: [câu hỏi, các lựa chọn, vị trí đáp án đúng]
  var QUIZ = {
    'Cầu lông': [
      ['Đánh đôi cầu lông, mỗi đội có mấy người trên sân?', ['1', '2', '3'], 1],
      ['Vật được đánh qua lại trong cầu lông gọi là gì?', ['Quả bóng', 'Quả cầu', 'Đĩa'], 1],
      ['Một trận cầu lông thông thường ai thắng trước mấy ván thì thắng trận?', ['1 ván', '2 ván', '4 ván'], 1],
      ['Trong đánh đơn, đường biên dọc nào được tính?', ['Đường biên trong', 'Đường biên ngoài', 'Cả hai'], 0]
    ],
    'Bóng đá': [
      ['Trận bóng đá 11 người có bao nhiêu phút thi đấu chính thức (chưa tính bù giờ)?', ['60', '80', '90'], 2],
      ['Mỗi đội bóng đá 11 người, tính cả thủ môn, có mấy cầu thủ trên sân?', ['10', '11', '12'], 1],
      ['Chấm phạt đền cách khung thành khoảng bao nhiêu mét?', ['9 m', '11 m', '16 m'], 1],
      ['Cầu thủ nhận thẻ đỏ thì sao?', ['Rời sân, đội chơi thiếu người', 'Nghỉ 5 phút rồi vào lại', 'Được thay ngay người khác'], 0]
    ],
    'Tennis': [
      ['Điểm đầu tiên ghi được trong một game tennis được gọi là mấy?', ['1', '10', '15'], 2],
      ['Tennis có bao nhiêu giải Grand Slam trong một năm?', ['3', '4', '5'], 1],
      ['Wimbledon thi đấu trên mặt sân nào?', ['Sân cỏ', 'Đất nện', 'Sân cứng'], 0],
      ['Loạt tie-break trong một set thường diễn ra khi tỷ số game là bao nhiêu?', ['4-4', '6-6', '8-8'], 1]
    ],
    'Pickleball': [
      ['Sân pickleball có kích thước giống sân đánh đôi của môn nào?', ['Cầu lông', 'Tennis', 'Bóng rổ'], 0],
      ['Người chơi pickleball dùng gì để đánh bóng?', ['Vợt đan dây', 'Vợt mặt đặc (paddle)', 'Tay không'], 1],
      ['Bóng pickleball có đặc điểm gì?', ['Bóng nhựa có lỗ', 'Bóng da', 'Bóng nỉ'], 0],
      ['Khu vực sát lưới không được vô-lê thường được gọi là gì?', ['Kitchen', 'Penalty', 'Paint'], 0]
    ],
    'Bóng rổ': [
      ['Mỗi đội bóng rổ (5x5) có mấy người trên sân?', ['5', '6', '7'], 0],
      ['Một quả ném phạt vào rổ được mấy điểm?', ['1', '2', '3'], 0],
      ['Ném vào rổ từ ngoài vạch 3 điểm được mấy điểm?', ['2', '3', '4'], 1],
      ['Vành rổ tiêu chuẩn cao khoảng bao nhiêu so với mặt sân?', ['2,50 m', '3,05 m', '3,50 m'], 1]
    ]
  };

  function make(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }
  function button(text, cls, onClick) {
    var b = make('button', cls, text);
    b.type = 'button';
    b.addEventListener('click', onClick);
    return b;
  }

  function menu() {
    body.textContent = '';
    body.appendChild(make('p', null, 'Chọn một môn để bắt đầu. Điểm chỉ tính cho lần chơi này.'));
    Object.keys(QUIZ).forEach(function (sport) {
      body.appendChild(button(sport, 'btn btn-outline-success me-2 mb-2', function () { ask(sport, 0, 0); }));
    });
  }

  function ask(sport, i, score) {
    var list = QUIZ[sport], q = list[i];
    body.textContent = '';
    body.appendChild(make('div', 'small text-muted', sport + ' · Câu ' + (i + 1) + '/' + list.length));
    body.appendChild(make('p', 'fw-semibold mt-1', q[0]));
    var buttons = q[1].map(function (text, idx) {
      var b = button(text, 'btn btn-outline-secondary quiz-option', function () {
        var right = idx === q[2];
        if (right) score++;
        buttons.forEach(function (x) { x.disabled = true; });
        buttons[q[2]].className = 'btn btn-success quiz-option';
        if (!right) b.className = 'btn btn-danger quiz-option';
        var note = make('div', 'mt-3 fw-semibold', right ? 'Chính xác!' : 'Chưa đúng. Đáp án: ' + q[1][q[2]]);
        note.setAttribute('role', 'status');
        body.appendChild(note);
        var next = button(i + 1 < list.length ? 'Câu tiếp' : 'Xem kết quả', 'btn btn-success mt-2', function () {
          if (i + 1 < list.length) ask(sport, i + 1, score); else result(sport, score);
        });
        body.appendChild(next);
        next.focus();
      });
      body.appendChild(b);
      return b;
    });
  }

  function result(sport, score) {
    body.textContent = '';
    body.appendChild(make('h5', null, 'Đạt ' + score + '/' + QUIZ[sport].length + ' câu ' + sport.toLowerCase()));
    body.appendChild(make('p', null, 'Thêm chút động lực để ra sân. Điểm này không lưu lại và không cộng vào chuỗi Streak.'));
    body.appendChild(button('Chơi môn khác', 'btn btn-outline-success', menu));
  }

  openBtn.addEventListener('click', function () { menu(); dlg.showModal(); });
  document.getElementById('quiz-close').addEventListener('click', function () { dlg.close(); });
  dlg.addEventListener('click', function (e) { if (e.target === dlg) dlg.close(); });
})();
