// Products. Rebuilt against the real screen - vanilla-dumps-047/vanilla-products.txt.
//
// Vanilla groups the products by drug type, each group under its own coloured title, as 100x100 tiles whose frame
// says whether the product is listed. A favourite shows twice: in the Favourites group at the top and in its own.
// Every heading folds its group. The detail column sits on the RIGHT.
//
// The price field commits on ENTER or with the step buttons: the renderer dispatches no blur and no change, so
// "leave the field and it takes the value" does not exist here and has to be something you can see.

var SEP = String.fromCharCode(31);

// A screen is budgeted at roughly 100 boxes and hard-capped near 200 - a rebuild costs about half a millisecond
// per box. A tile is three boxes, so this many keeps a page inside the budget with room for the chrome.
var PAGE = 36;

var appEl = document.getElementById('app');
var listEl = document.getElementById('products');
var emptyEl = document.getElementById('empty');
var pagerEl = document.getElementById('pager');
var detailEl = document.getElementById('detail');
var instructionEl = document.getElementById('instruction');

var state = { rev: 0, products: [] };
var detail = null;
var selectedId = null;
var page = 0;

// Groups the player folded, by class. Vanilla starts every group open and forgets on close; so does this.
var folded = {};

// The drug types vanilla names, with the class that carries each title colour.
// In vanilla's own order, which is not alphabetical, and every one of them is shown whether or not the player has
// discovered anything in it - an empty heading with "None" under it is how the app says what is still to come.
var CATEGORIES = [
  { key: 'Marijuana', label: function () { return t('Marijuana'); }, cls: 'marijuana' },
  { key: 'Methamphetamine', label: function () { return t('Methamphetamine'); }, cls: 'meth' },
  { key: 'Shrooms', label: function () { return t('Shrooms'); }, cls: 'shrooms' },
  { key: 'Cocaine', label: function () { return t('Cocaine'); }, cls: 'cocaine' },
];

function readList() {
  state = parse(s1.call('reflash-products.state', ''), { rev: 0, products: [] });
  if (!state.products) state.products = [];
}

function readDetail() {
  if (!selectedId) { detail = null; return; }

  var data = parse(s1.call('reflash-products.state', 'item:' + selectedId), null);
  detail = data && data.product ? data.product : null;
  if (data && typeof data.rev === 'number') state.rev = data.rev;
}

function parse(raw, fallback) {
  if (!raw) return fallback;
  try { return JSON.parse(raw); } catch (e) { s1.log('state did not parse: ' + e); return fallback; }
}

function render() {
  renderList();
  renderDetail();
}

function renderList() {
  listEl.replaceChildren();
  emptyEl.className = state.products.length ? 'empty' : 'empty on';

  group(t('Favourites'), 'favourites', state.products.filter(function (p) { return p.fav; }));

  // One group per drug type, always, in the order the game made the products.
  var used = {};
  for (var c = 0; c < CATEGORIES.length; c++) {
    var cat = CATEGORIES[c];
    var members = state.products.filter(function (p) { return p.quality === cat.key; });

    for (var m = 0; m < members.length; m++) used[members[m].id] = true;

    group(cat.label(), cat.cls, members);
  }

  // Anything whose type this page does not know about still has to appear - a silent omission would look like a
  // missing product rather than a missing category.
  var rest = state.products.filter(function (p) { return !used[p.id]; });
  if (rest.length) group(t('Other'), 'other', rest);

  renderPager();
}

function group(label, cls, products) {
  var section = document.createElement('div');
  section.className = 'section';

  var open = !folded[cls];

  var head = document.createElement('button');
  head.className = 'sec-head';
  head.appendChild(picture(open ? 'sec-arrow open' : 'sec-arrow', 'chevron-' + cls + '.png'));
  head.appendChild(text('sec-title ' + cls, label));
  if (cls === 'favourites') head.appendChild(picture('sec-star', 'star-on.png'));

  head.addEventListener('click', function () {
    folded[cls] = open;
    renderList();
  });
  section.appendChild(head);
  listEl.appendChild(section);

  // Folded, vanilla hides the tiles and the "None" alike and keeps only the heading.
  if (!open) return;

  if (!products.length) {
    section.appendChild(text('cat-none', t('None')));
    return;
  }

  var tiles = document.createElement('div');
  tiles.className = 'tiles';

  var max = Math.min(products.length, PAGE);
  for (var i = 0; i < max; i++) tiles.appendChild(tile(products[i]));

  section.appendChild(tiles);

  if (products.length > max) section.appendChild(text('cat-none', t('+{0} more', products.length - max)));
}

function picture(cls, src) {
  var img = document.createElement('img');
  img.className = cls;
  img.setAttribute('src', src);
  return img;
}

function tile(p) {
  var el = document.createElement('div');
  el.className = 'tile' + (p.listed ? ' listed' : '') + (p.id === selectedId ? ' on' : '');
  el.setAttribute('data-id', p.id);

  // Vanilla puts a star on every tile, grey, and turns it yellow for a favourite.
  var star = document.createElement('button');
  star.className = 'star' + (p.fav ? ' on' : '');
  star.setAttribute('data-id', p.id);
  star.appendChild(picture('', p.fav ? 'star-on.png' : 'star-off.png'));

  star.addEventListener('click', function (e) {
    if (e.stopPropagation) e.stopPropagation();
    act('fav' + SEP + p.id + SEP + (p.fav ? '0' : '1'));
  });

  el.appendChild(star);

  // Vanilla's tile is the product's own icon and nothing else - the name lives in the detail panel. The picture
  // arrives a few per tick, so a tile falls back to its name until then rather than opening empty.
  var shade = document.createElement('div');
  shade.className = 'tile-shade';
  el.appendChild(shade);

  if (p.icon) {
    var icon = document.createElement('img');
    icon.className = 'tile-icon';
    icon.setAttribute('src', 's1://icon-' + p.id);
    icon.setAttribute('width', '49');
    icon.setAttribute('height', '49');
    el.appendChild(icon);
  } else {
    var name = document.createElement('div');
    name.className = 'tile-name';
    name.textContent = p.name;
    el.appendChild(name);
  }

  // The corner mark says whether the product is for sale, not what it costs - vanilla keeps the price in the
  // detail panel. Money while it is listed, a red cross while it is not.
  var badge = document.createElement('div');
  badge.className = 'tile-badge';
  badge.appendChild(picture('', p.listed ? 'icon-money.png' : 'icon-cross.png'));
  el.appendChild(badge);

  el.addEventListener('click', pick);
  return el;
}

function renderPager() {
  pagerEl.replaceChildren();
}

function pick(e) {
  selectedId = e.currentTarget.getAttribute('data-id');
  readDetail();
  appEl.classList.add('show-detail');
  render();
}

function renderDetail() {
  detailEl.replaceChildren();
  instructionEl.className = detail ? 'instruction' : 'instruction on';

  if (!detail) return;

  var body = document.createElement('div');
  body.className = 'detail-body';

  // Vanilla's own order and wording: the name, the asking price beside its suggestion, the sale toggle as a
  // question with a tick, the effects as a bulleted list, and the addictiveness as a bar with its reading under it.
  body.appendChild(text('detail-name', detail.name));

  body.appendChild(priceField());
  body.appendChild(saleRow());
  body.appendChild(bullets(t('Effects'), detail.properties));
  body.appendChild(addictiveness());

  // Recipe(s): how this product is made, one line per recipe. Vanilla draws base + mixer + result as three icons;
  // the names say the same thing and read at this size, where three 20px pictures would not. The block is absent
  // rather than empty for a base product, which is what vanilla does - it switches the whole row off.
  if (detail.recipe && detail.recipe.length) {
    var field = document.createElement('div');
    field.className = 'field';
    field.appendChild(text('field-label', detail.recipe.length > 1 ? t('Recipes') : t('Recipe')));

    for (var r = 0; r < detail.recipe.length; r++) field.appendChild(text('recipe', detail.recipe[r]));
    body.appendChild(field);
  }

  detailEl.appendChild(body);
}

/// One row, as vanilla has it: the label, the field, and what the market says it is worth.
function priceField() {
  var row = document.createElement('div');
  row.className = 'price-row';

  row.appendChild(text('field-label', t('Asking Price')));

  var input = document.createElement('input');
  input.className = 'price-input';
  input.value = '$' + detail.price;
  // keydown is the only key event delivered, and only for Enter - which is exactly the commit gesture. There is no
  // blur and no change here, so "leave the field and it takes the value" does not exist and must not be implied.
  input.addEventListener('keydown', function (e) {
    if (e.key === 'Enter') setPrice(String(e.value).split('$').join(''));
  });
  row.appendChild(input);

  row.appendChild(text('suggested', t('Suggested: ${0}', detail.value)));
  return row;
}

function stepButton(label, delta) {
  var btn = document.createElement('button');
  btn.className = 'step';
  btn.textContent = label;
  btn.addEventListener('click', function () { setPrice(String(detail.price + delta)); });
  return btn;
}

function setPrice(value) {
  var n = parseInt(value, 10);
  if (isNaN(n)) return;
  if (n < 0) n = 0;

  act('price' + SEP + detail.id + SEP + String(n));
}

/// "List For Sale?" with a tick after it - a question and its answer, which is how vanilla puts it. The star is
/// this app's own: vanilla marks a favourite on the tile, and the tile is where it is shown.
function saleRow() {
  var row = document.createElement('div');
  row.className = 'sale-row';

  row.appendChild(text('field-label', t('List For Sale?')));

  // A picture, not a letter: the game's text atlases carry Latin-1 and have no check mark, and a 'Y' is visibly
  // not what vanilla draws.
  var tick = document.createElement('button');
  tick.className = 'tick' + (detail.listed ? ' on' : '');

  var mark = document.createElement('img');
  mark.setAttribute('src', 'icon-check.png');
  tick.appendChild(mark);

  tick.addEventListener('click', function () {
    act('list' + SEP + detail.id + SEP + (detail.listed ? '0' : '1'));
  });
  row.appendChild(tick);

  return row;
}

/// The effects, one per line with a bullet, in the green vanilla writes them in.
function bullets(label, values) {
  var field = document.createElement('div');
  field.className = 'field';
  field.appendChild(text('field-label', label));

  var list = document.createElement('div');
  list.className = 'chiplist';

  if (!values || !values.length) {
    list.appendChild(text('prop none', t('None')));
  } else {
    // Each effect in its own colour, which is the game's, not a guess - vanilla writes the name in the effect's
    // LabelColor and the mod sends that colour along with the name.
    // A middle dot, which the font atlases DO carry - a bullet at U+2022 would draw as an empty box.
    for (var i = 0; i < values.length; i++) {
      var line = text('prop', '· ' + values[i].text);
      if (values[i].colour) line.setAttribute('style', 'color:' + values[i].colour);
      list.appendChild(line);
    }
  }

  field.appendChild(list);
  return field;
}

/// A bar that runs white to red, with the percentage under it - vanilla's own shape for this number.
function addictiveness() {
  var field = document.createElement('div');
  field.className = 'field';
  field.appendChild(text('field-label', t('Addictiveness')));

  var bar = document.createElement('div');
  bar.className = 'bar';

  var mark = document.createElement('div');
  mark.className = 'bar-mark';
  mark.setAttribute('style', 'left:' + Math.round(Math.max(0, Math.min(100, detail.addictiveness)) * 0.98) + '%');
  bar.appendChild(mark);

  field.appendChild(bar);
  field.appendChild(text('bar-value', detail.addictiveness + '%'));
  return field;
}

function chips(label, values) {
  var field = document.createElement('div');
  field.className = 'field';
  field.appendChild(text('field-label', label));

  var list = document.createElement('div');
  list.className = 'chiplist';
  for (var i = 0; i < values.length; i++) {
    var chip = document.createElement('div');
    chip.className = 'prop';
    chip.textContent = values[i];
    list.appendChild(chip);
  }

  field.appendChild(list);
  return field;
}

function text(cls, value) {
  var el = document.createElement('div');
  el.className = cls;
  el.textContent = value;
  return el;
}

function act(command) {
  s1.call('reflash-products.act', command);
  readList();
  readDetail();
  render();
}

document.getElementById('back').addEventListener('click', toList);

document.addEventListener('back', function (e) {
  if (s1.orientation !== 'portrait') return;
  if (!appEl.classList.contains('show-detail')) return;

  e.preventDefault();
  toList();
});

function toList() {
  appEl.classList.remove('show-detail');
  selectedId = null;
  detail = null;
  render();
}

s1.on('reflash-products.changed', function () {
  readList();
  readDetail();
  render();
});

// Everything the page writes from script is drawn again in the new language.
window.addEventListener('languagechange', render);

readList();
render();
