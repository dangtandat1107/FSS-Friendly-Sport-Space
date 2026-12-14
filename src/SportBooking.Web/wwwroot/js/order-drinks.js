// Hộp thoại đặt sân và đồ uống kèm. JavaScript thuần, không dùng thư viện.
// Luồng: khách bấm ô xanh trên lịch lưới -> mở hộp thoại (phần trên: thông tin sân, phần dưới: chọn đồ uống)
// -> số lượng đổi thì tổng tiền cập nhật ngay, đồng thời hỏi server (debounce) để lấy quà tặng, khuyến mãi và tổng chính xác
// -> bấm "Bỏ qua" hoặc "Thêm vào đơn" thì gửi form tới Bookings/Create hoặc Bookings/CreateBookingWithItems.
(function () {
  'use strict';

  var dlg = document.getElementById('book-dialog');
  if (!dlg) return;   // chỉ khách hàng đã đăng nhập mới có hộp thoại này

  var $ = function (id) { return document.getElementById(id); };
  var el = {
    form: $('bk-form'), court: $('bk-court'), hour: $('bk-hour'), hours: $('bk-hours'),
    slotInfo: $('bk-slotinfo'), name: $('bk-name'), sport: $('bk-sport'), start: $('bk-start'), courtPrice: $('bk-court-price'),
    drinks: $('bk-drinks'), banners: $('bk-banners'), products: $('bk-products'), msg: $('bk-drinks-msg'),
    items: $('bk-items'), skip: $('bk-skip'), add: $('bk-add'), close: $('bk-close'),
    sumCourt: $('bk-sum-court'), sumDrinks: $('bk-sum-drinks'), sumTotal: $('bk-sum-total'), gifts: $('bk-gifts'),
    tabs: $('bk-tabs'), promo: $('bk-promo'), promoText: $('bk-promo-text'), promoTrack: $('bk-promo-track'), promoFill: $('bk-promo-fill')
  };
  var productsUrl = dlg.getAttribute('data-products-url');
  var quoteUrl = dlg.getAttribute('data-quote-url');
  var SKIP_TEXT = 'Bỏ qua, chỉ đặt sân';

  var state = null;       // trạng thái của lần mở hiện tại
  var cache = {};         // mã sân -> dữ liệu sản phẩm đã tải (mở lại cùng sân không phải tải lại)

  function pad(n) { return (n < 10 ? '0' : '') + n; }
  function hm(min) { return pad(Math.floor(min / 60)) + ':' + pad(min % 60); }   // phút từ 0:00 -> "18:30"
  function money(n) { return Number(n).toLocaleString('vi-VN') + ' đ'; }

  // Tạo phần tử bằng DOM API (textContent) nên dữ liệu từ server không thể chèn HTML vào trang
  function h(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }

  /* ---------- Mở hộp thoại khi bấm ô xanh ---------- */
  document.querySelectorAll('.cal-grid button.cal-free').forEach(function (btn) {
    btn.addEventListener('click', function () { open(btn); });
  });

  function open(btn) {
    state = {
      courtId: +btn.dataset.court, pricePerHour: +btn.dataset.price, startMinute: +btn.dataset.start, slotMinutes: +btn.dataset.dur,
      qty: {}, catalog: null, quote: null, seq: 0, timer: null, toasted: {},
      cards: {}, tabs: {}, activeTab: null   // cards: mã sản phẩm -> phần tử thẻ; tabs: mã nhóm -> nút tab
    };

    // Cho chọn thêm slot nếu các slot liền sau của cùng sân cũng còn trống (tối đa data-maxslots, tức tối đa 4 giờ)
    var maxSlots = +btn.dataset.maxslots || 1, max = 1, nx = btn.closest('.cal-slot').nextElementSibling;
    while (max < maxSlots && nx && nx.querySelector('button.cal-free')) { max++; nx = nx.nextElementSibling; }
    el.hours.innerHTML = '';
    for (var n = 1; n <= max; n++) {
      var o = document.createElement('option');
      o.value = n;
      o.textContent = n + ' slot (' + n * state.slotMinutes + ' phút: ' + hm(state.startMinute) + ' - ' + hm(state.startMinute + n * state.slotMinutes) + ')';
      el.hours.appendChild(o);
    }

    // Phần trên: thông tin sân
    el.court.value = state.courtId;
    el.hour.value = state.startMinute;   // gửi lên server dạng phút từ 0:00; server kiểm tra lại có đúng mốc slot không
    el.name.textContent = btn.dataset.name;
    el.sport.textContent = btn.dataset.sport || '';
    el.start.textContent = hm(state.startMinute);

    // Phần dưới: xóa dữ liệu lần trước, tải sản phẩm
    el.items.innerHTML = '';
    el.banners.innerHTML = '';
    el.msg.textContent = '';
    el.products.innerHTML = '';
    el.tabs.innerHTML = '';
    el.promo.hidden = true;
    el.products.appendChild(h('div', 'text-muted small', 'Đang tải danh sách đồ uống...'));
    el.drinks.hidden = false;
    el.add.hidden = false;
    el.skip.textContent = SKIP_TEXT;
    refreshSummary();
    dlg.showModal();
    loadProducts();
  }

  /* ---------- Tải danh sách sản phẩm của sân (AJAX) ---------- */
  function getJson(url) {
    return fetch(url, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
      .then(function (r) { if (!r.ok) throw new Error('HTTP ' + r.status); return r.json(); });
  }

  function loadProducts() {
    var id = state.courtId;
    var ready = cache[id] ? Promise.resolve(cache[id]) : getJson(productsUrl + '?courtId=' + id).then(function (d) { cache[id] = d; return d; });
    ready.then(function (data) {
      if (!state || state.courtId !== id) return;   // khách đã đóng hoặc mở sân khác trong lúc chờ
      state.catalog = data;
      renderProducts(data);
      scheduleQuote(0);   // giỏ trống vẫn hỏi server để biết khách có quà theo chuỗi tập luyện không
    }).catch(function () {
      el.products.innerHTML = '';
      el.msg.textContent = 'Không tải được danh sách đồ uống. Bạn vẫn có thể bấm "' + SKIP_TEXT + '".';
      el.add.hidden = true;
    });
  }

  /* ---------- Tab danh mục ---------- */
  // Mỗi tab gom một hoặc nhiều loại (CategoryKey là tên giá trị enum ProductCategory). Loại lạ chưa có tab thì rơi vào tab cuối
  var GROUPS = [
    { key: 'Water', label: 'Nước suối', cats: ['Water'] },
    { key: 'Electrolyte', label: 'Bù điện giải', cats: ['Electrolyte'] },
    { key: 'EnergyTea', label: 'Tăng lực & trà', cats: ['EnergyTea'] },
    { key: 'SoftDrink', label: 'Nước ngọt', cats: ['SoftDrink'] },
    { key: 'Snack', label: 'Ăn nhẹ', cats: ['Snack'] },
    { key: 'Accessory', label: 'Phụ kiện', cats: ['Towel', 'Accessory'] }
  ];
  function groupOf(p) {
    for (var i = 0; i < GROUPS.length; i++) if (GROUPS[i].cats.indexOf(p.categoryKey) >= 0) return GROUPS[i];
    return GROUPS[GROUPS.length - 1];
  }

  // Hình minh họa khi chưa có ảnh (hoặc ảnh lỗi). Chuỗi SVG cố định trong mã nguồn, không lấy từ server nên chèn bằng innerHTML là an toàn.
  // Màu nền và màu nét theo loại nằm trong courts.css (.cat-Water, ...).
  var SVG_OPEN = '<svg viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">';
  var BOTTLE = '<rect x="19" y="4" width="10" height="5" rx="1.5"/><path d="M20 9v4l-4 5v22a3 3 0 0 0 3 3h10a3 3 0 0 0 3-3V18l-4-5V9"/>';
  var SVGS = {
    Water: SVG_OPEN + BOTTLE + '<path d="M16 28c2.7-2 5.3 2 8 0s5.3-2 8 0"/></svg>',                                   // chai nước
    Electrolyte: SVG_OPEN + BOTTLE + '<path d="M25 23l-5 8h4l-1 6 5-8h-4z"/></svg>',                                   // chai có tia điện
    EnergyTea: SVG_OPEN + '<rect x="15" y="10" width="18" height="31" rx="3"/><path d="M21 10V7h6v3M15 16h18M15 35h18M25 20l-4 6h3l-1 5 4-6h-3z"/></svg>',   // lon tăng lực
    SoftDrink: SVG_OPEN + '<path d="M14 16h20l-2.5 24a2 2 0 0 1-2 1.8h-11a2 2 0 0 1-2-1.8z"/><path d="M12 16h24M26 16l3-9h5M17 25h14"/></svg>',               // ly + ống hút
    Snack: SVG_OPEN + '<path d="M13 11c-2 15 6 27 25 27 2 0 3-2 1-3-12-1-17-9-17-21z"/><path d="M13 11l3-4M20 14c1 8 5 14 12 17"/></svg>',                  // chuối
    Towel: SVG_OPEN + '<rect x="8" y="17" width="32" height="15" rx="4"/><path d="M8 23h32M8 27h32M14 12v-3M24 12V8M34 12V9"/></svg>',                     // khăn lạnh
    Accessory: SVG_OPEN + '<path d="M12 17h24l-2 24H14z"/><path d="M18 21v-6a6 6 0 0 1 12 0v6"/></svg>'                                                    // túi phụ kiện
  };
  function placeholder(media, p) {
    var key = SVGS[p.categoryKey] ? p.categoryKey : 'Accessory';
    media.className = 'drink-img cat-' + key;
    media.innerHTML = SVGS[key];
  }

  function renderProducts(data) {
    el.products.innerHTML = '';
    el.tabs.innerHTML = '';
    state.cards = {}; state.tabs = {};
    // Sân chưa có sản phẩm: ẩn phần đồ uống, nút đổi thành "Xác nhận đặt sân"
    if (!data.products.length) {
      el.drinks.hidden = true;
      el.add.hidden = true;
      el.skip.textContent = 'Xác nhận đặt sân';
      updatePromo();
      return;
    }

    // Nhãn "Streak tặng nước" chỉ gắn trên nước suối rẻ nhất còn hàng (đúng món PromotionService sẽ tặng); chỉ để hiển thị
    var streakId = null;
    if (data.streakThreshold > 0 && data.streakDays >= data.streakThreshold) {
      data.products.filter(function (p) { return p.categoryKey === 'Water' && p.available > 0; })
        .sort(function (a, b) { return a.price - b.price; })
        .slice(0, 1).forEach(function (p) { streakId = p.id; });
    }
    data.products.forEach(function (p) {
      var c = card(p, data, p.id === streakId);
      state.cards[p.id] = c;
      el.products.appendChild(c.root);
    });

    GROUPS.filter(function (g) { return data.products.some(function (p) { return groupOf(p) === g; }); }).forEach(function (g) {
      var t = h('button', 'drink-tab'); t.type = 'button'; t.setAttribute('role', 'tab');
      t.appendChild(h('span', null, g.label));
      var n = h('span', 'tab-count', '0'); n.hidden = true; t.appendChild(n);
      t.addEventListener('click', function () { selectTab(g.key); });
      el.tabs.appendChild(t);
      state.tabs[g.key] = { btn: t, count: n, group: g };
    });
    var first = GROUPS.filter(function (g) { return state.tabs[g.key]; })[0];
    selectTab(first.key);
    updateAddButton();
    updatePromo();
  }

  // Bấm tab chỉ ẩn/hiện thẻ bằng thuộc tính hidden, không tải lại; số lượng đã chọn nằm trong state nên đổi tab không mất
  function selectTab(key) {
    state.activeTab = key;
    Object.keys(state.tabs).forEach(function (k) {
      var on = k === key;
      state.tabs[k].btn.classList.toggle('active', on);
      state.tabs[k].btn.setAttribute('aria-selected', on ? 'true' : 'false');
    });
    state.catalog.products.forEach(function (p) { state.cards[p.id].root.hidden = groupOf(p).key !== key; });
    if (state.tabs[key].btn.scrollIntoView) state.tabs[key].btn.scrollIntoView({ block: 'nearest', inline: 'nearest' });   // tab dài trên điện thoại vẫn thấy tab đang chọn
  }

  // Số món đã chọn trên mỗi tab (hiện ở góc tab để khách biết món đã chọn nằm tab nào)
  function updateTabCounts() {
    var sums = {};
    state.catalog.products.forEach(function (p) {
      var k = groupOf(p).key; sums[k] = (sums[k] || 0) + (state.qty[p.id] || 0);
    });
    Object.keys(state.tabs).forEach(function (k) {
      var n = sums[k] || 0;
      state.tabs[k].count.textContent = n; state.tabs[k].count.hidden = n === 0;
    });
  }

  // Một thẻ ngang: ảnh 64x64 | tên, mô tả, giá | nút "+" (bấm xong bung cụm "- n +")
  function card(p, data, streakBadge) {
    var soldOut = p.available <= 0;
    var root = h('div', 'drink-card' + (soldOut ? ' soldout' : ''));
    root.dataset.id = p.id;

    // Nhãn khuyến mãi nổi trên thẻ (chỉ hiển thị; quà thật do server tính)
    var badges = h('div', 'drink-badges');
    if (p.isBottle && data.bulkThreshold > 0) badges.appendChild(h('span', 'drink-badge bulk', 'Mua ' + data.bulkThreshold + ' tặng ' + data.bulkReward));
    if (streakBadge) badges.appendChild(h('span', 'drink-badge streak', 'Streak tặng nước'));
    if (badges.childNodes.length) root.appendChild(badges);

    var media = h('div', 'drink-img');
    if (p.imageUrl) {
      var im = document.createElement('img');
      im.alt = p.name; im.loading = 'lazy';
      im.addEventListener('error', function () { media.innerHTML = ''; placeholder(media, p); });   // ảnh thiếu hoặc lỗi: hiện hình minh họa, không vỡ bố cục
      im.src = p.imageUrl;
      media.appendChild(im);
    } else placeholder(media, p);
    root.appendChild(media);

    var info = h('div', 'drink-info');
    info.appendChild(h('div', 'drink-name', p.name));
    if (p.description) info.appendChild(h('div', 'drink-desc', p.description));
    var meta = h('div', 'drink-meta');
    meta.appendChild(h('span', 'drink-price', money(p.price)));
    if (soldOut || p.available <= 5) meta.appendChild(h('span', 'drink-stock ' + (soldOut ? 'out' : 'low'), soldOut ? 'Hết hàng' : 'Chỉ còn ' + p.available));
    info.appendChild(meta);
    root.appendChild(info);

    var act = h('div', 'drink-act');
    var add = h('button', 'add-btn', '+'); add.type = 'button';
    add.setAttribute('aria-label', 'Thêm ' + p.name); add.disabled = soldOut;
    var q = h('div', 'qty'); q.hidden = true;
    var minus = h('button', 'qty-btn', '−'); minus.type = 'button'; minus.setAttribute('aria-label', 'Giảm số lượng ' + p.name);
    var val = h('span', 'qty-val', '0'); val.setAttribute('aria-live', 'polite');
    var plus = h('button', 'qty-btn plus', '+'); plus.type = 'button'; plus.setAttribute('aria-label', 'Tăng số lượng ' + p.name);
    q.appendChild(minus); q.appendChild(val); q.appendChild(plus);
    act.appendChild(add); act.appendChild(q);
    root.appendChild(act);

    var c = { root: root, add: add, qty: q, minus: minus, plus: plus, val: val };
    add.addEventListener('click', function () { setQty(p, 1); });
    minus.addEventListener('click', function () { setQty(p, (state.qty[p.id] || 0) - 1); });
    plus.addEventListener('click', function () { setQty(p, (state.qty[p.id] || 0) + 1); });
    return c;
  }

  function setQty(p, want) {
    var cur = state.qty[p.id] || 0;
    var next = Math.max(0, Math.min(p.maxQty, want));   // không vượt tồn kho hay giới hạn mỗi đơn
    if (next === cur) return;
    state.qty[p.id] = next;

    var c = state.cards[p.id];
    c.val.textContent = next;
    c.add.hidden = next > 0;
    c.qty.hidden = next === 0;
    c.plus.disabled = next >= p.maxQty;
    c.root.classList.toggle('in-cart', next > 0);
    if (next > 0 && cur === 0) c.plus.focus();   // vừa bung cụm "- n +": giữ tiêu điểm cho người dùng bàn phím

    state.quote = null;   // số liệu cũ không còn đúng, hiện tạm tính cho tới khi server trả lời
    refreshSummary();
    updateAddButton();
    updateTabCounts();
    updatePromo();
    scheduleQuote(250);
  }

  // Thanh tiến độ "mua X chai tặng Y". Đếm đúng như PromotionService: chỉ tính các loại là "chai" (isBottle). Cập nhật ngay khi đổi số lượng;
  // món quà cụ thể vẫn do server trả về và hiện ở dòng "Tặng ..." bên dưới
  function updatePromo() {
    var T = state && state.catalog ? state.catalog.bulkThreshold : 0;
    var R = state && state.catalog ? state.catalog.bulkReward : 0;
    if (!T || !R || el.drinks.hidden) { el.promo.hidden = true; return; }
    var n = 0;
    state.catalog.products.forEach(function (p) { if (p.isBottle) n += state.qty[p.id] || 0; });
    var done = n >= T, pct = Math.min(100, Math.round(n * 100 / T));
    el.promo.hidden = false;
    el.promo.classList.toggle('done', done);
    el.promoFill.style.width = pct + '%';
    el.promoTrack.setAttribute('aria-valuenow', pct);
    el.promoText.textContent = done
      ? 'Đủ ' + T + ' chai: bạn được tặng ' + R + ' chai miễn phí (chai rẻ nhất trong đơn).'
      : 'Thêm ' + (T - n) + ' chai nữa để được tặng ' + R + ' chai miễn phí (' + n + '/' + T + ').';
  }

  /* ---------- Tính tiền ---------- */
  function localDrinks() {
    var sum = 0;
    if (state.catalog) state.catalog.products.forEach(function (p) { sum += (state.qty[p.id] || 0) * p.price; });
    return sum;
  }
  function totalQty() { var n = 0; for (var k in state.qty) n += state.qty[k]; return n; }
  function itemsParam() {
    var parts = [];
    for (var k in state.qty) if (state.qty[k] > 0) parts.push(k + ':' + state.qty[k]);
    return parts.join(',');
  }

  // Tiền nước và quà tặng: ưu tiên số server vừa tính, chưa có thì dùng tạm tính ngay trên trình duyệt
  function refreshSummary() {
    var slots = +el.hours.value || 1;
    var court = Math.round(state.pricePerHour * state.slotMinutes * slots / 60);   // (phút mỗi slot / 60) x giá giờ x số slot, làm tròn như server
    el.slotInfo.textContent = 'Bạn đang đặt ' + slots + ' slot (' + slots * state.slotMinutes + ' phút)';
    var drinks = state.quote ? state.quote.drinksTotal : localDrinks();
    el.courtPrice.textContent = money(court);
    el.sumCourt.textContent = money(court);
    el.sumDrinks.textContent = money(drinks);
    el.sumTotal.textContent = money(court + drinks);

    el.gifts.innerHTML = '';
    if (state.quote) state.quote.lines.filter(function (l) { return l.isFree; }).forEach(function (l) {
      el.gifts.appendChild(h('div', 'gift-line', '🎁 Tặng ' + l.quantity + ' x ' + l.name + ' (0 đ)'));
    });
  }

  function hasGift() { return !!(state.quote && state.quote.lines.some(function (l) { return l.isFree; })); }

  // Nút "Thêm vào đơn" bật khi có món được chọn hoặc có quà tặng; tắt khi server báo lỗi (hết hàng, vượt giới hạn)
  function updateAddButton() {
    var errs = state.quote && !state.quote.ok;
    el.add.disabled = !!errs || (totalQty() === 0 && !hasGift());
    el.add.title = el.add.disabled && !errs ? 'Chọn ít nhất 1 món để thêm vào đơn' : '';
  }

  /* ---------- Hỏi server: khuyến mãi, quà tặng, tổng tiền chính xác ---------- */
  function scheduleQuote(delay) {
    clearTimeout(state.timer);
    var mySeq = ++state.seq;
    state.timer = setTimeout(function () {
      getJson(quoteUrl + '?courtId=' + state.courtId + '&items=' + encodeURIComponent(itemsParam()))
        .then(function (q) {
          if (!state || mySeq !== state.seq) return;   // đã có thay đổi mới hơn, bỏ kết quả cũ
          state.quote = q;
          showBanners(q);
          el.msg.textContent = q.ok ? '' : q.errors.join(' ');
          refreshSummary();
          updateAddButton();
        })
        .catch(function () { /* mất mạng tạm thời: giữ tạm tính, server vẫn kiểm tra lại lúc đặt thật */ });
    }, delay);
  }

  function showBanners(q) {
    el.banners.innerHTML = '';
    q.banners.forEach(function (b) {
      el.banners.appendChild(h('div', 'promo-banner promo-' + b.kind, b.text));
      // Toast khi khuyến mãi vừa được áp dụng (mỗi khuyến mãi báo một lần trong một lần mở hộp thoại)
      var key = b.kind + '|' + b.text;
      if (!state.toasted[key]) {
        state.toasted[key] = true;
        if (window.showToast) window.showToast(b.text, 5000);
      }
    });
  }

  /* ---------- Hai nút hành động ---------- */
  // "Bỏ qua": không gửi mặt hàng nào, form gửi tới Bookings/Create như cũ (chỉ đặt sân)
  el.skip.addEventListener('click', function () { el.items.innerHTML = ''; });

  // "Thêm vào đơn & thanh toán": đưa các món đã chọn vào form (Items[0].ProductId, Items[0].Quantity ...), gửi tới CreateBookingWithItems.
  // Giá và quà tặng không gửi lên: server tự tính lại.
  el.add.addEventListener('click', function () {
    el.items.innerHTML = '';
    var i = 0;
    Object.keys(state.qty).forEach(function (id) {
      if (state.qty[id] > 0) {
        [['ProductId', id], ['Quantity', state.qty[id]]].forEach(function (f) {
          var inp = document.createElement('input');
          inp.type = 'hidden'; inp.name = 'Items[' + i + '].' + f[0]; inp.value = f[1];
          el.items.appendChild(inp);
        });
        i++;
      }
    });
  });

  // Chống bấm hai lần: khóa nút ngay sau khi trình duyệt đã lấy xong địa chỉ gửi
  el.form.addEventListener('submit', function () {
    setTimeout(function () { el.skip.disabled = true; el.add.disabled = true; }, 0);
  });

  /* ---------- Đóng hộp thoại ---------- */
  el.hours.addEventListener('change', function () { refreshSummary(); });
  el.close.addEventListener('click', function () { dlg.close(); });
  dlg.addEventListener('click', function (e) { if (e.target === dlg) dlg.close(); });   // bấm ra ngoài thì đóng
  dlg.addEventListener('close', function () {
    if (state) clearTimeout(state.timer);
    state = null;
    el.skip.disabled = false; el.add.disabled = false;   // mở lại sau khi đặt lỗi thì nút dùng được
  });
})();
