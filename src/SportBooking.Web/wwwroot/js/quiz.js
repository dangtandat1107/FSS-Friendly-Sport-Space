// "Thử tài": quiz kiến thức thể thao. Điểm chỉ nằm trong biến JS, không gửi lên server, không lưu CSDL.
(function () {
  'use strict';
  var dlg = document.getElementById('quiz-dialog');
  var openBtn = document.getElementById('quiz-open');
  if (!dlg || !openBtn) return;
  var body = document.getElementById('quiz-body');

  // Mỗi câu chữ: [câu hỏi, các lựa chọn, vị trí đáp án đúng]
  var QUIZ = {
    'Cầu lông': [
      ['Đánh đôi cầu lông, mỗi đội có mấy người trên sân?', ['1', '2', '3'], 1],
      ['Vật được đánh qua lại trong cầu lông gọi là gì?', ['Quả bóng', 'Quả cầu', 'Đĩa'], 1],
      ['Một trận cầu lông thông thường ai thắng trước mấy ván thì thắng trận?', ['1 ván', '2 ván', '4 ván'], 1],
      ['Trong đánh đơn, đường biên dọc nào được tính?', ['Đường biên trong', 'Đường biên ngoài', 'Cả hai'], 0],
      ['Lưới cầu lông cao bao nhiêu ở hai cột lưới?', ['1,55 m', '1,72 m', '2,43 m'], 0]
    ],
    'Bóng đá': [
      ['Trận bóng đá 11 người có bao nhiêu phút thi đấu chính thức (chưa tính bù giờ)?', ['60', '80', '90'], 2],
      ['Mỗi đội bóng đá 11 người, tính cả thủ môn, có mấy cầu thủ trên sân?', ['10', '11', '12'], 1],
      ['Chấm phạt đền cách khung thành khoảng bao nhiêu mét?', ['9 m', '11 m', '16 m'], 1],
      ['Cầu thủ nhận thẻ đỏ thì sao?', ['Rời sân, đội chơi thiếu người', 'Nghỉ 5 phút rồi vào lại', 'Được thay ngay người khác'], 0],
      ['Khung thành sân 11 người rộng bao nhiêu?', ['5,32 m', '7,32 m', '9,15 m'], 1]
    ],
    'Tennis': [
      ['Điểm đầu tiên ghi được trong một game tennis được gọi là mấy?', ['1', '10', '15'], 2],
      ['Tennis có bao nhiêu giải Grand Slam trong một năm?', ['3', '4', '5'], 1],
      ['Wimbledon thi đấu trên mặt sân nào?', ['Sân cỏ', 'Đất nện', 'Sân cứng'], 0],
      ['Loạt tie-break trong một set thường diễn ra khi tỷ số game là bao nhiêu?', ['4-4', '6-6', '8-8'], 1],
      ['Khi hai bên cùng đạt 40 điểm trong một game thì gọi là gì?', ['Deuce', 'Love', 'Ace'], 0]
    ],
    'Pickleball': [
      ['Sân pickleball có kích thước giống sân đánh đôi của môn nào?', ['Cầu lông', 'Tennis', 'Bóng rổ'], 0],
      ['Người chơi pickleball dùng gì để đánh bóng?', ['Vợt đan dây', 'Vợt mặt đặc (paddle)', 'Tay không'], 1],
      ['Bóng pickleball có đặc điểm gì?', ['Bóng nhựa có lỗ', 'Bóng da', 'Bóng nỉ'], 0],
      ['Khu vực sát lưới không được vô-lê thường được gọi là gì?', ['Kitchen', 'Penalty', 'Paint'], 0],
      ['Một ván pickleball phổ thông thường chơi đến bao nhiêu điểm (thắng cách 2)?', ['11', '21', '25'], 0]
    ],
    'Bóng rổ': [
      ['Mỗi đội bóng rổ (5x5) có mấy người trên sân?', ['5', '6', '7'], 0],
      ['Một quả ném phạt vào rổ được mấy điểm?', ['1', '2', '3'], 0],
      ['Ném vào rổ từ ngoài vạch 3 điểm được mấy điểm?', ['2', '3', '4'], 1],
      ['Vành rổ tiêu chuẩn cao khoảng bao nhiêu so với mặt sân?', ['2,50 m', '3,05 m', '3,50 m'], 1],
      ['Theo luật FIBA, một trận bóng rổ 5x5 gồm mấy hiệp, mỗi hiệp mấy phút?', ['2 hiệp x 20 phút', '4 hiệp x 10 phút', '3 hiệp x 15 phút'], 1]
    ]
  };

  // Câu đoán vận động viên qua ảnh. Ảnh đặt trong wwwroot/images/quiz (tên tệp cố ý không chứa tên người để không lộ đáp án).
  // fallback: câu chữ hiện thay khi ảnh thiếu hoặc lỗi. credit: tác giả + giấy phép, hiện sau khi trả lời (giấy phép CC BY bắt buộc ghi).
  var PHOTOS = {
    'Cầu lông': [
      { file: 'caulong-1.jpg', names: ['Viktor Axelsen', 'Kento Momota', 'Lee Chong Wei', 'Anders Antonsen'], credit: '',
        fallback: 'Tay vợt cầu lông người Đan Mạch, huy chương vàng đơn nam Olympic Tokyo 2020 và Paris 2024. Đó là ai?' },
      { file: 'caulong-2.jpg', names: ['Lin Dan', 'Chen Long', 'Lee Chong Wei', 'Shi Yuqi'], credit: '',
        fallback: 'Tay vợt Trung Quốc biệt danh "Super Dan", vô địch đơn nam Olympic 2008 và 2012. Đó là ai?' },
      { file: 'caulong-3.jpg', names: ['Nguyễn Tiến Minh', 'Phạm Cao Cường', 'Nguyễn Hải Đăng', 'Lê Đức Phát'], credit: '',
        fallback: 'Tay vợt cầu lông Việt Nam giành huy chương đồng đơn nam giải vô địch thế giới 2013. Đó là ai?' }
    ],
    'Bóng đá': [
      { file: 'bongda-1.jpg', names: ['Cristiano Ronaldo', 'Kylian Mbappé', 'Neymar', 'Robert Lewandowski'], credit: '',
        fallback: 'Tiền đạo người Bồ Đào Nha sinh ở Madeira, từng khoác áo Manchester United, Real Madrid và Juventus. Đó là ai?' },
      { file: 'bongda-2.jpg', names: ['Lionel Messi', 'Ángel Di María', 'Luis Suárez', 'Sergio Agüero'], credit: '',
        fallback: 'Cầu thủ Argentina trưởng thành từ lò La Masia của Barcelona, đội trưởng đội vô địch World Cup 2022. Đó là ai?' }
    ],
    'Tennis': [
      { file: 'tennis-1.jpg', names: ['Novak Djokovic', 'Rafael Nadal', 'Roger Federer', 'Andy Murray'], credit: '',
        fallback: 'Tay vợt người Serbia, huy chương vàng đơn nam Olympic Paris 2024. Đó là ai?' },
      { file: 'tennis-2.jpg', names: ['Serena Williams', 'Venus Williams', 'Naomi Osaka', 'Coco Gauff'], credit: '',
        fallback: 'Tay vợt nữ người Mỹ có 23 danh hiệu đơn Grand Slam, em gái của Venus. Đó là ai?' }
    ],
    'Bóng rổ': [
      { file: 'bongro-1.jpg', names: ['LeBron James', 'Kevin Durant', 'Kobe Bryant', 'Anthony Davis'], credit: '',
        fallback: 'Ngôi sao bóng rổ Mỹ có biệt danh "King James". Đó là ai?' },
      { file: 'bongro-2.jpg', names: ['Stephen Curry', 'Klay Thompson', 'Kyrie Irving', 'Damian Lillard'], credit: '',
        fallback: 'Hậu vệ gắn liền với Golden State Warriors, nổi tiếng với những cú ném 3 điểm. Đó là ai?' }
    ]
  };

  // Đưa câu ảnh về cùng dạng [câu hỏi, lựa chọn, vị trí đúng, ảnh] và đặt trước câu chữ. Tên đúng luôn khai báo đầu tiên, khi hiện thì xáo trộn.
  Object.keys(PHOTOS).forEach(function (sport) {
    QUIZ[sport] = PHOTOS[sport].map(function (p) {
      var names = p.names.slice();
      for (var i = names.length - 1; i > 0; i--) {
        var j = Math.floor(Math.random() * (i + 1)), t = names[i]; names[i] = names[j]; names[j] = t;
      }
      return ['Vận động viên trong ảnh là ai?', names, names.indexOf(p.names[0]), p];
    }).concat(QUIZ[sport]);
  });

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
    var prompt = make('p', 'fw-semibold mt-1', q[0]);
    body.appendChild(prompt);
    var photo = q[3];
    if (photo) {
      var img = make('img', 'quiz-photo');
      img.alt = 'Ảnh vận động viên cần đoán';
      img.width = 200; img.height = 200;
      img.addEventListener('error', function () { img.remove(); prompt.textContent = photo.fallback; });
      img.src = '/images/quiz/' + photo.file;
      body.appendChild(img);
    }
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
        if (photo && photo.credit && img.isConnected) body.appendChild(make('div', 'small text-muted', 'Ảnh: ' + photo.credit));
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
