// The "controls" window: every kind of element a web UI has, one tab page per family, each with the
// contract's id, name and starting value, and a "changed <id>=<value>" line for every change.
'use strict';
document.title = 'UIA Fixture: controls (' + Fx.key + ')';
const el = Fx.el;
const $ = id => document.getElementById(id);
const START = new Date(2026, 5, 15, 8, 30, 0);
const changed = Fx.changed;

function status(text) {
  $('statusText').textContent = text;
  changed('statusText', text);
}

// ------------------------------------------------------------------ menus (menu bar, tool bar drop-downs)

/** The menu a menu button opens: the role=menu next to it. */
const menuOf = button => button.parentElement.querySelector(':scope > [role=menu]');

function closeMenus(except) {
  for (const b of document.querySelectorAll('[aria-haspopup=menu][aria-expanded=true]')) {
    const m = menuOf(b);
    if (except && m && m.contains(except)) continue;
    if (except && b === except) continue;
    b.setAttribute('aria-expanded', 'false');
    if (m) m.hidden = true;
  }
}

function toggleMenu(button) {
  const m = menuOf(button);
  const open = button.getAttribute('aria-expanded') !== 'true';
  closeMenus(button);
  button.setAttribute('aria-expanded', String(open));
  m.hidden = !open;
}

const menuActions = {
  menuNew: () => status('New project'),
  menuOpen: () => openProjectDialog(),
  zoom50: () => changed('zoom', '50 %'),
  zoom100: () => changed('zoom', '100 %'),
  zoom200: () => changed('zoom', '200 %'),
};

document.addEventListener('click', e => {
  const button = e.target.closest('[aria-haspopup=menu]');
  if (button) { toggleMenu(button); return; }
  const item = e.target.closest('[role=menuitem], [role=menuitemcheckbox]');
  if (item) {
    if (item.getAttribute('role') === 'menuitemcheckbox') {
      const on = item.getAttribute('aria-checked') !== 'true';
      item.setAttribute('aria-checked', String(on));
      changed(item.id, on ? 'True' : 'False');
    } else if (!item.id.startsWith('zoom')) {
      Fx.log('menu ' + item.id);
    }
    closeMenus();
    if (menuActions[item.id]) menuActions[item.id]();
    return;
  }
  if (!e.target.closest('[role=menu]')) closeMenus();
});
document.addEventListener('keydown', e => { if (e.key === 'Escape') closeMenus(); });

// ------------------------------------------------------------------ tool bar

$('toolRefresh').addEventListener('click', () => status('Refreshed'));
$('toolPin').addEventListener('click', () => {
  const on = $('toolPin').getAttribute('aria-pressed') !== 'true';
  $('toolPin').setAttribute('aria-pressed', String(on));
  changed('toolPin', on ? 'True' : 'False');
});
$('toolRecord').addEventListener('click', () => Fx.log('tool record'));
$('toolPalette').addEventListener('change', () => changed('toolPalette', $('toolPalette').value));
$('toolSearch').addEventListener('input', () => changed('toolSearch', $('toolSearch').value));

// ------------------------------------------------------------------ "Open project" (an in-page modal dialog)

function openProjectDialog() {
  const d = $('openProjectDialog');
  $('projectName').value = 'default.cfg';
  d.returnValue = '';
  d.showModal();
}
$('projectOk').addEventListener('click', () => $('openProjectDialog').close('ok'));
$('projectCancel').addEventListener('click', () => $('openProjectDialog').close('cancel'));
$('projectName').addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); $('openProjectDialog').close('ok'); } });
$('openProjectDialog').addEventListener('close', () =>
  changed('openProject', $('openProjectDialog').returnValue === 'ok' ? $('projectName').value : 'canceled'));

// ------------------------------------------------------------------ pages

/** A label and a control in one row; the control is named by the label (aria-label) unless named is false. */
function row(page, label, control, named = true) {
  if (named && !control.hasAttribute('aria-label') && !control.hasAttribute('aria-labelledby')) control.setAttribute('aria-label', label);
  page.append(el('div', { class: 'row' }, el('span', { class: 'label' }, label), control));
  return control;
}

function textPage(page) {
  const single = row(page, 'Single line', el('input', { type: 'text', id: 'singleLine', class: 'control', value: 'Model A', style: 'width:260px' }));
  single.addEventListener('input', () => changed('singleLine', single.value));

  const multi = row(page, 'Multi line', el('textarea', { id: 'multiLine', class: 'control', style: 'width:260px;height:60px' }));
  multi.value = 'line 1\nline 2\nline 3';
  multi.addEventListener('input', () => changed('multiLine', multi.value.split(/\r?\n/).join('|')));

  // A masked box: digits only, shown as 00.00.0000 (the dots are the mask's).
  const masked = row(page, 'Masked date', el('input', { type: 'text', id: 'maskedDate', class: 'control', value: '15.06.2026', inputmode: 'numeric', maxlength: 10, style: 'width:120px' }));
  masked.addEventListener('input', () => {
    const digits = masked.value.replace(/\D/g, '').slice(0, 8);
    let text = digits.slice(0, 2);
    if (digits.length > 2) text += '.' + digits.slice(2, 4);
    if (digits.length > 4) text += '.' + digits.slice(4, 8);
    masked.value = text;
    changed('maskedDate', text);
  });

  // Rich text: an editable region with formatting, as web editors are built.
  const rich = row(page, 'Rich text', el('div', { id: 'richText', class: 'control', contenteditable: 'true', role: 'textbox', 'aria-multiline': 'true', style: 'width:260px;height:60px;border:1px solid #999;background:#fff;padding:2px;overflow:auto' },
    'Plain and ', el('b', {}, 'bold'), ' text.'));
  let richLast = rich.innerText;
  let richInput = false;
  const richChanged = () => {
    const text = rich.innerText.replace(/\n$/, '');
    if (text === richLast) return;
    richLast = text;
    changed('richText', text);
  };
  rich.addEventListener('input', () => { richInput = true; richChanged(); });
  // An editor also watches its DOM (ProseMirror does): a change made without an input event is caught
  // here, and noted, so the log tells which way it came.
  new MutationObserver(() => {
    if (richInput) { richInput = false; return; }
    const before = richLast;
    richChanged();
    if (richLast !== before) Fx.log('note richText changed without an input event');
  }).observe(rich, { childList: true, characterData: true, subtree: true });

  const password = row(page, 'Password', el('input', { type: 'password', id: 'password', class: 'control', value: 'secret', style: 'width:160px' }));
  password.addEventListener('input', () => changed('password', 'length ' + password.value.length));

  row(page, 'Read only', el('input', { type: 'text', id: 'readOnly', class: 'control', value: 'fixed value', readonly: true, style: 'width:160px' }));

  const link = el('a', { id: 'manualLink', href: '#manual', class: 'control' }, 'Open the manual');
  link.addEventListener('click', e => { e.preventDefault(); Fx.log('link manual'); });
  page.append(el('div', { class: 'row' }, el('span', { class: 'label' }, 'Link'), link));

  // No accessible name of its own: the name comes from its <label>.
  const serial = el('input', { type: 'text', id: 'serialNumber', class: 'control', style: 'width:160px' });
  serial.addEventListener('input', () => changed('serialNumber', serial.value));
  page.append(el('div', { class: 'row' }, el('label', { class: 'label', for: 'serialNumber' }, 'Serial number:'), serial));
}

function choicesPage(page) {
  // A three-state check box: Unchecked, Checked, Indeterminate in turn, as WinForms cycles them.
  const three = el('input', { type: 'checkbox', id: 'threeState', 'aria-label': 'Three-state' });
  let threeState = 'Unchecked';
  three.addEventListener('click', () => {
    threeState = { Unchecked: 'Checked', Checked: 'Indeterminate', Indeterminate: 'Unchecked' }[threeState];
    three.checked = threeState === 'Checked';
    three.indeterminate = threeState === 'Indeterminate';
    changed('threeState', threeState);
  });
  row(page, 'Three-state', el('span', { class: 'control' }, three, ' Use reference'), false);

  const unit = el('fieldset', { id: 'unitGroup', class: 'control', style: 'display:flex;gap:12px;margin:0' }, el('legend', {}, 'Unit'));
  for (const u of ['Celsius', 'Fahrenheit', 'Kelvin']) {
    const rb = el('input', { type: 'radio', name: 'unit', id: 'unit' + u, checked: u === 'Celsius' });
    rb.addEventListener('change', () => { if (rb.checked) changed('unit', u); });
    unit.append(el('label', {}, rb, ' ' + u));
  }
  row(page, 'Unit', unit, false);

  const editable = row(page, 'Editable combo', el('input', { type: 'text', id: 'editableCombo', class: 'control', list: 'editableComboItems', value: 'Model A', style: 'width:200px' }));
  page.append(el('datalist', { id: 'editableComboItems' }, ['Model A', 'Model B', 'Model C'].map(t => el('option', { value: t }))));
  editable.addEventListener('input', () => changed('editableCombo', editable.value));

  const list = row(page, 'List combo', el('select', { id: 'listCombo', class: 'control', style: 'width:200px' }, ['Low', 'Medium', 'High'].map(t => el('option', { text: t, selected: t === 'Medium' }))));
  list.addEventListener('change', () => changed('listCombo', list.value));

  // "Simple" combo (always open): the nearest HTML has is a list box that is always shown.
  const simple = row(page, 'Simple combo', el('select', { id: 'simpleCombo', class: 'control', size: 3, style: 'width:200px' }, ['Alpha', 'Beta', 'Gamma'].map(t => el('option', { text: t }))));
  simple.selectedIndex = -1;
  simple.addEventListener('change', () => changed('simpleCombo', simple.value));

  const multi = row(page, 'Multi-select list', el('select', { id: 'multiList', class: 'control', multiple: true, size: 5, style: 'width:200px' },
    Array.from({ length: 8 }, (_, i) => el('option', { text: 'Channel ' + (i + 1) }))));
  multi.addEventListener('change', () => changed('multiList', Array.from(multi.selectedOptions).map(o => o.text).join('|')));

  const checks = el('div', { id: 'checkedList', class: 'control', role: 'group', 'aria-label': 'Checked list', style: 'width:200px;height:90px;overflow:auto;border:1px solid #999;background:#fff;padding:2px' });
  for (let i = 1; i <= 5; i++) {
    const cb = el('input', { type: 'checkbox', id: 'checkedList' + i });
    cb.addEventListener('change', () => changed('checkedList', Array.from(checks.querySelectorAll('input:checked')).map(c => c.parentElement.textContent.trim()).join('|')));
    checks.append(el('label', { style: 'display:block' }, cb, ' Alarm ' + i));
  }
  row(page, 'Checked list', checks, false);

  // A spin box of words: a text box with the spinbutton role (HTML has no such element); arrows step it.
  const domainItems = ['High', 'Medium', 'Low'];
  const domain = el('input', { type: 'text', id: 'domainUpDown', role: 'spinbutton', value: 'Low', 'aria-valuemin': 0, 'aria-valuemax': 2, 'aria-valuenow': 2, 'aria-valuetext': 'Low', style: 'width:96px' });
  let domainIndex = 2;
  const setDomain = i => {
    domainIndex = i;
    domain.value = domainItems[i];
    domain.setAttribute('aria-valuenow', String(i));
    domain.setAttribute('aria-valuetext', domainItems[i]);
    changed('domainUpDown', domainItems[i]);
  };
  domain.addEventListener('keydown', e => {
    if (e.key === 'ArrowUp' && domainIndex > 0) { e.preventDefault(); setDomain(domainIndex - 1); }
    if (e.key === 'ArrowDown' && domainIndex < domainItems.length - 1) { e.preventDefault(); setDomain(domainIndex + 1); }
  });
  domain.addEventListener('change', () => {
    const i = domainItems.findIndex(t => t.toLowerCase() === domain.value.trim().toLowerCase());
    if (i >= 0 && i !== domainIndex) setDomain(i);
  });
  row(page, 'Domain up-down', el('span', { class: 'control' }, domain,
    el('span', { 'aria-hidden': 'true', style: 'display:inline-flex;flex-direction:column;vertical-align:middle' },
      el('button', { tabindex: -1, style: 'padding:0 4px;font-size:8px', onclick: () => { if (domainIndex > 0) setDomain(domainIndex - 1); } }, '▲'),
      el('button', { tabindex: -1, style: 'padding:0 4px;font-size:8px', onclick: () => { if (domainIndex < 2) setDomain(domainIndex + 1); } }, '▼'))), false);
  domain.setAttribute('aria-label', 'Domain up-down');

  const dec = row(page, 'Decimal up-down', el('input', { type: 'number', id: 'decimalUpDown', class: 'control', min: 0, max: 1000, step: 0.01, value: '12.50', style: 'width:120px' }));
  dec.addEventListener('change', () => changed('decimalUpDown', String(Number(dec.value))));

  const track = row(page, 'Track bar', el('input', { type: 'range', id: 'trackBar', class: 'control', min: 0, max: 100, value: '30', step: 1, style: 'width:260px' }));
  track.addEventListener('input', () => changed('trackBar', track.value));

  row(page, 'Progress', el('progress', { id: 'progressBar', class: 'control', value: 65, max: 100, style: 'width:260px' }));

  const log = el('button', { id: 'logValues', class: 'control' }, 'Log values');
  log.addEventListener('click', () => Fx.log('values decimalUpDown=' + String(Number(dec.value)) + ' domainUpDown=' + domain.value));
  row(page, 'Check', log, false);
}

function datesPage(page) {
  /** A picker whose value is a Date: date and time inputs change their part, the rest stays. */
  function picker(id, label, attrs, toValue) {
    let value = new Date(START);
    const input = row(page, label, el('input', Object.assign({ id, class: 'control' }, attrs)));
    input.value = toValue(value);
    input.addEventListener('change', () => {
      const d = Fx.parseLocal(input.value, value);
      if (!d) return;
      value = d;
      changed(id, Fx.fmt(value));
    });
    return input;
  }
  const date = d => Fx.localValue(d).slice(0, 10);
  picker('shortDate', 'Short date', { type: 'date', style: 'width:160px' }, date);
  // HTML has no long-date picker (weekday and month names): the same date input, in the locale's form.
  picker('longDate', 'Long date', { type: 'date', style: 'width:260px' }, date);
  picker('timeOnly', 'Time only', { type: 'time', step: 1, style: 'width:120px' }, d => Fx.localValue(d).slice(11));
  picker('customDate', 'Custom', { type: 'datetime-local', style: 'width:200px' }, d => Fx.localValue(d).slice(0, 16));

  // An optional date: a check box and the date it enables.
  let optional = new Date(START);
  const optCheck = el('input', { type: 'checkbox', id: 'optionalDate', 'aria-label': 'Optional date' });
  const optDate = el('input', { type: 'date', id: 'optionalDateValue', 'aria-label': 'Optional date value', disabled: true, style: 'width:140px' });
  optDate.value = date(optional);
  optCheck.addEventListener('change', () => {
    optDate.disabled = !optCheck.checked;
    changed('optionalDate', optCheck.checked ? Fx.fmt(optional) : 'unchecked');
  });
  optDate.addEventListener('change', () => {
    const d = Fx.parseLocal(optDate.value, optional);
    if (!d) return;
    optional = d;
    changed('optionalDate', Fx.fmt(optional));
  });
  page.append(el('div', { class: 'row' }, el('span', { class: 'label' }, 'Optional date'), el('span', { class: 'control' }, optCheck, ' ', optDate)));

  // A month calendar: HTML has none; an ARIA grid of days, as web date pickers build it.
  let selected = new Date(START.getFullYear(), START.getMonth(), START.getDate());
  let shown = new Date(selected.getFullYear(), selected.getMonth(), 1);
  const cal = el('table', { id: 'calendar', role: 'grid', 'aria-label': 'Calendar' });
  const longFmt = new Intl.DateTimeFormat(undefined, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
  const monthFmt = new Intl.DateTimeFormat(undefined, { month: 'long', year: 'numeric' });
  function render() {
    cal.replaceChildren();
    const prev = el('button', { 'aria-label': 'Previous month', onclick: () => { shown.setMonth(shown.getMonth() - 1); render(); } }, '◀');
    const next = el('button', { 'aria-label': 'Next month', onclick: () => { shown.setMonth(shown.getMonth() + 1); render(); } }, '▶');
    cal.append(el('caption', {}, prev, ' ', monthFmt.format(shown), ' ', next));
    const head = el('tr', {});
    const monday = new Date(2026, 5, 15);
    for (let i = 0; i < 7; i++) {
      const d = new Date(monday); d.setDate(monday.getDate() + i);
      head.append(el('th', { role: 'columnheader', abbr: d.toLocaleDateString(undefined, { weekday: 'long' }) }, d.toLocaleDateString(undefined, { weekday: 'short' })));
    }
    cal.append(el('thead', {}, head));
    const body = el('tbody', {});
    const first = new Date(shown);
    const offset = (first.getDay() + 6) % 7;
    let tr = el('tr', {});
    for (let i = 0; i < offset; i++) tr.append(el('td', { role: 'gridcell' }));
    for (let day = new Date(first); day.getMonth() === shown.getMonth(); day.setDate(day.getDate() + 1)) {
      if (tr.children.length === 7) { body.append(tr); tr = el('tr', {}); }
      const d = new Date(day);
      const isSel = d.getTime() === selected.getTime();
      tr.append(el('td', { role: 'gridcell', 'aria-selected': String(isSel), 'aria-label': longFmt.format(d), tabindex: isSel ? 0 : -1,
        onclick: () => { selected = d; render(); changed('calendar', Fx.fmt(d).slice(0, 10)); } }, String(d.getDate())));
    }
    body.append(tr);
    cal.append(body);
  }
  render();
  page.append(el('div', { class: 'row', style: 'align-items:flex-start' }, el('span', { class: 'label' }, 'Calendar'), cal));
}

function listsPage(page) {
  const lists = el('div', { class: 'lists' });
  page.append(lists);

  // A details list: a grid with a check box per row, rows in two groups.
  const table = el('table', { id: 'detailsView', role: 'grid', 'aria-label': 'Cameras' });
  table.append(el('thead', {}, el('tr', { role: 'row' },
    el('th', { role: 'columnheader', 'aria-label': 'Checked' }), el('th', { role: 'columnheader' }, 'Serial'),
    el('th', { role: 'columnheader' }, 'Model'), el('th', { role: 'columnheader' }, 'Status'))));
  const groups = { usb: el('tbody', { role: 'rowgroup', 'aria-label': 'USB' }), eth: el('tbody', { role: 'rowgroup', 'aria-label': 'Ethernet' }) };
  groups.usb.append(el('tr', { class: 'group' }, el('th', { colspan: 4, role: 'rowheader' }, 'USB')));
  groups.eth.append(el('tr', { class: 'group' }, el('th', { colspan: 4, role: 'rowheader' }, 'Ethernet')));
  for (let i = 1; i <= 200; i++) {
    const name = 'Camera ' + Fx.pad(i, 3);
    const cb = el('input', { type: 'checkbox', 'aria-label': 'Checked', tabindex: -1 });
    cb.addEventListener('change', () => changed('detailsView.checked', name + '=' + (cb.checked ? 'True' : 'False')));
    const tr = el('tr', { role: 'row', 'aria-selected': 'false', 'data-name': name },
      el('td', { role: 'gridcell' }, cb),
      el('td', { role: 'gridcell' }, name),
      el('td', { role: 'gridcell' }, i % 3 === 0 ? 'Model B' : 'Model A'),
      el('td', { role: 'gridcell' }, i % 2 === 0 ? 'connected' : 'offline'));
    (i % 4 === 0 ? groups.eth : groups.usb).append(tr);
  }
  table.append(groups.usb, groups.eth);
  table.addEventListener('click', e => {
    if (e.target instanceof HTMLInputElement) return;
    const tr = e.target.closest('tr[role=row][data-name]');
    if (!tr) return;
    for (const s of table.querySelectorAll('tr[aria-selected=true]')) s.setAttribute('aria-selected', 'false');
    tr.setAttribute('aria-selected', 'true');
    changed('detailsView', tr.dataset.name);
  });
  lists.append(el('div', { class: 'scroll', id: 'detailsScroll' }, table));

  // An icon view: a list box laid out in a grid.
  const icons = el('div', { id: 'iconView', role: 'listbox', 'aria-label': 'Icons', 'aria-orientation': 'horizontal' });
  for (let i = 1; i <= 30; i++) {
    const t = 'Icon ' + Fx.pad(i);
    icons.append(el('div', { role: 'option', 'aria-selected': 'false', 'aria-label': t }, el('span', { class: 'icon', 'aria-hidden': 'true' }), el('span', { 'aria-hidden': 'true' }, t)));
  }
  icons.addEventListener('click', e => {
    const o = e.target.closest('[role=option]');
    if (!o) return;
    for (const s of icons.querySelectorAll('[aria-selected=true]')) s.setAttribute('aria-selected', 'false');
    o.setAttribute('aria-selected', 'true');
    changed('iconView', o.getAttribute('aria-label'));
  });
  lists.append(icons);

  // A virtual list: 100,000 rows, only those in view are in the page (as web apps virtualize).
  const total = 100000, rowH = 22;
  const virt = el('div', { id: 'virtualView', role: 'grid', 'aria-label': 'Virtual rows', 'aria-rowcount': String(total + 1), 'aria-colcount': '2', class: 'scroll', tabindex: 0 });
  virt.append(el('div', { role: 'row', 'aria-rowindex': '1', class: 'vhead' }, el('div', { role: 'columnheader' }, 'Row'), el('div', { role: 'columnheader' }, 'Value')));
  const spacer = el('div', { style: 'position:relative;height:' + (total * rowH) + 'px' });
  virt.append(spacer);
  let selectedRow = -1;
  const rowName = i => 'Row ' + Fx.pad(i + 1, 6);
  function renderRows() {
    const first = Math.max(0, Math.floor(virt.scrollTop / rowH) - 5);
    const last = Math.min(total - 1, Math.ceil((virt.scrollTop + virt.clientHeight) / rowH) + 5);
    spacer.replaceChildren();
    for (let i = first; i <= last; i++) {
      spacer.append(el('div', { role: 'row', class: 'vrow', 'aria-rowindex': String(i + 2), 'aria-selected': String(i === selectedRow), 'data-index': String(i), style: 'top:' + (i * rowH) + 'px' },
        el('div', { role: 'gridcell', class: 'vcell' }, rowName(i)), el('div', { role: 'gridcell', class: 'vcell' }, String((i * 7) % 1000))));
    }
  }
  virt.addEventListener('scroll', renderRows);
  virt.addEventListener('click', e => {
    const r = e.target.closest('[data-index]');
    if (!r) return;
    selectedRow = Number(r.dataset.index);
    renderRows();
    changed('virtualView', rowName(selectedRow));
  });
  lists.append(virt);
  requestAnimationFrame(renderRows);

  // A tree with check boxes: Sensors, a lazily loaded group, a chain of five levels; collapsed.
  const tree = el('ul', { id: 'checkTree', role: 'tree', 'aria-label': 'Channels' });
  function node(text, parent, level) {
    const li = el('li', { role: 'treeitem', 'aria-label': text, 'aria-level': String(level), 'aria-selected': 'false', 'aria-checked': 'false', 'data-text': text },
      el('span', { class: 'node' },
        el('span', { class: 'twisty', 'aria-hidden': 'true' }),
        el('span', { class: 'box', 'aria-hidden': 'true' }),
        el('span', { class: 'text' }, text)));
    parent.append(li);
    return li;
  }
  function children(li) {
    let g = li.querySelector(':scope > ul');
    if (!g) {
      g = el('ul', { role: 'group', hidden: true });
      li.append(g);
      li.setAttribute('aria-expanded', 'false');
      li.querySelector(':scope > .node > .twisty').textContent = '▸';
    }
    return g;
  }
  const level = li => Number(li.getAttribute('aria-level'));
  const sensors = node('Sensors', tree, 1);
  node('Sensor A', children(sensors), 2);
  node('Sensor B', children(sensors), 2);
  const lazy = node('Lazy group', tree, 1);
  lazy.dataset.lazy = '1';
  node('(loading)', children(lazy), 2);
  let chainParent = tree;
  for (let d = 1; d <= 5; d++) {
    const li = node('Level ' + d, chainParent, d);
    if (d < 5) chainParent = children(li);
  }
  function setExpanded(li, open) {
    const g = li.querySelector(':scope > ul');
    if (!g) return;
    if (open && li.dataset.lazy === '1') {
      li.dataset.lazy = '';
      g.replaceChildren();
      for (let i = 1; i <= 3; i++) node('Lazy item ' + i, g, level(li) + 1);
      Fx.log('tree loaded lazy');
    }
    g.hidden = !open;
    li.setAttribute('aria-expanded', String(open));
    li.querySelector(':scope > .node > .twisty').textContent = open ? '▾' : '▸';
  }
  function select(li) {
    for (const s of tree.querySelectorAll('[aria-selected=true]')) s.setAttribute('aria-selected', 'false');
    li.setAttribute('aria-selected', 'true');
    const path = [];
    for (let n = li; n && n !== tree; n = n.parentElement) if (n.getAttribute && n.getAttribute('role') === 'treeitem') path.unshift(n.dataset.text);
    changed('checkTree', path.join('\\'));
  }
  function check(li) {
    const on = li.getAttribute('aria-checked') !== 'true';
    li.setAttribute('aria-checked', String(on));
    li.querySelector(':scope > .node > .box').textContent = on ? '✓' : '';
    changed('checkTree.checked', li.dataset.text + '=' + (on ? 'True' : 'False'));
  }
  tree.addEventListener('click', e => {
    const li = e.target.closest('[role=treeitem]');
    if (!li) return;
    if (e.target.classList.contains('twisty')) setExpanded(li, li.getAttribute('aria-expanded') !== 'true');
    else if (e.target.classList.contains('box')) check(li);
    else select(li);
  });
  tree.addEventListener('dblclick', e => {
    const li = e.target.closest('[role=treeitem]');
    if (li && li.hasAttribute('aria-expanded')) setExpanded(li, li.getAttribute('aria-expanded') !== 'true');
  });
  tree.addEventListener('keydown', e => {
    const li = e.target.closest('[role=treeitem]');
    if (!li) return;
    if (e.key === ' ') { e.preventDefault(); check(li); }
    if (e.key === 'ArrowRight' && li.getAttribute('aria-expanded') === 'false') setExpanded(li, true);
    if (e.key === 'ArrowLeft' && li.getAttribute('aria-expanded') === 'true') setExpanded(li, false);
  });
  lists.append(tree);
  window.checkTreeApi = { setExpanded, select, check };
}

function gridPage(page) {
  page.style.display = 'flex';
  page.style.flexDirection = 'column';
  const columns = ['Name', 'Enabled', 'Mode', 'Value', 'Action'];
  const table = el('table', { id: 'grid', role: 'grid', 'aria-label': 'Items' });
  const headRow = el('tr', { role: 'row' });
  for (const c of columns) {
    const th = el('th', { role: 'columnheader', 'data-column': c, 'aria-sort': c === 'Action' ? null : 'none' }, c);
    if (c !== 'Action') th.addEventListener('click', () => sortBy(th));
    headRow.append(th);
  }
  table.append(el('thead', {}, headRow));
  const body = el('tbody', {});
  for (let i = 1; i <= 500; i++) {
    const name = 'Item ' + Fx.pad(i, 3);
    const enabled = el('input', { type: 'checkbox', checked: i % 2 === 0 });
    enabled.addEventListener('change', () => changed('grid[' + name + ',Enabled]', enabled.checked ? 'True' : 'False'));
    const mode = el('select', {}, ['Auto', 'Manual', 'Off'].map(t => el('option', { text: t })));
    mode.addEventListener('change', () => changed('grid[' + name + ',Mode]', mode.value));
    const value = el('input', { type: 'text', value: String(i * 10) });
    value.addEventListener('change', () => changed('grid[' + name + ',Value]', value.value));
    const run = el('button', { tabindex: -1 }, 'Run');
    run.addEventListener('click', () => Fx.log('grid run ' + name));
    body.append(el('tr', { role: 'row', 'data-index': String(i) },
      el('td', { role: 'gridcell' }, name), el('td', { role: 'gridcell' }, enabled), el('td', { role: 'gridcell' }, mode),
      el('td', { role: 'gridcell' }, value), el('td', { role: 'gridcell' }, run)));
  }
  table.append(body);
  let sortColumn = null, ascending = true;
  function sortBy(th) {
    const c = th.dataset.column;
    ascending = sortColumn === c ? !ascending : true;
    sortColumn = c;
    for (const h of headRow.querySelectorAll('th[aria-sort]')) h.setAttribute('aria-sort', h === th ? (ascending ? 'ascending' : 'descending') : 'none');
    const idx = columns.indexOf(c);
    const key = tr => {
      const cell = tr.children[idx];
      const input = cell.querySelector('input, select');
      if (!input) return cell.textContent;
      if (input.type === 'checkbox') return input.checked ? 1 : 0;
      return c === 'Value' && input.value !== '' && !isNaN(Number(input.value)) ? Number(input.value) : input.value;
    };
    const rows = Array.from(body.children);
    rows.sort((a, b) => { const x = key(a), y = key(b); const r = x < y ? -1 : x > y ? 1 : 0; return ascending ? r : -r; });
    body.append(...rows);
    changed('grid.sort', c + ' ' + (ascending ? 'Ascending' : 'Descending'));
  }
  page.append(el('div', { class: 'scroll', id: 'gridScroll' }, table));
}

function propertiesPage(page) {
  // A property grid: HTML has none; a two-column table of names and editors, in categories.
  const table = el('table', { id: 'properties', role: 'grid', 'aria-label': 'Properties', style: 'width:520px' });
  const body = el('tbody', {});
  const prop = (name, editor, read) => {
    editor.setAttribute('aria-label', name);
    editor.addEventListener('change', () => changed('prop.' + name, read(editor)));
    body.append(el('tr', { role: 'row' }, el('th', { role: 'rowheader', style: 'width:160px' }, name), el('td', { role: 'gridcell' }, editor)));
  };
  const category = name => body.append(el('tr', { role: 'row', class: 'category' }, el('th', { role: 'rowheader', colspan: 2 }, name)));
  const select = (items, value) => el('select', {}, items.map(t => el('option', { text: t, selected: t === value })));
  category('Camera');
  prop('Name', el('input', { type: 'text', value: 'Model A' }), e => e.value);
  prop('Emissivity', el('input', { type: 'number', step: 0.01, min: 0, max: 1, value: '0.95' }), e => e.value === '' ? '' : String(Number(e.value)));
  prop('Enabled', select(['True', 'False'], 'True'), e => e.value);
  prop('Mode', select(['Auto', 'Manual', 'Off'], 'Auto'), e => e.value);
  category('Look');
  prop('Color', el('input', { type: 'color', value: '#ff0000' }), e => e.value.toUpperCase());
  prop('Started', el('input', { type: 'datetime-local', value: '2026-06-15T08:30' }), e => { const d = Fx.parseLocal(e.value); return d ? Fx.fmt(d) : e.value; });
  table.append(body);
  page.append(table);
}

function scrollPage(page) {
  const panel = el('div', { id: 'scrollPanel', role: 'group', 'aria-label': 'Scrolling panel', class: 'scroll' });
  for (let i = 1; i <= 59; i++) {
    panel.append(el('button', { id: 'scrollButton' + Fx.pad(i), style: 'top:' + (8 + (i - 1) * 32) + 'px', onclick: () => Fx.log('scroll button ' + i) }, 'Button ' + Fx.pad(i)));
  }
  panel.append(el('button', { id: 'farButton', style: 'top:' + (8 + 59 * 32) + 'px', onclick: () => Fx.log('far button') }, 'Far button'));
  // A spacer below the last button, so it can scroll fully into view.
  panel.append(el('div', { style: 'position:absolute;top:' + (8 + 60 * 32) + 'px;height:8px;width:1px' }));
  panel.addEventListener('scroll', () => changed('scrollPanel', String(Math.round(panel.scrollTop))));
  page.append(panel);
}

function oddPage(page) {
  // An "owner-drawn" list: a list box whose items the page draws itself.
  const owner = el('div', { id: 'ownerDrawnList', role: 'listbox', 'aria-label': 'Owner-drawn list', class: 'control', tabindex: 0 });
  for (const [t, c] of [['Red', '#d33'], ['Green', '#3a3'], ['Blue', '#36c']])
    owner.append(el('div', { role: 'option', 'aria-selected': 'false' }, el('span', { class: 'swatch', style: 'background:' + c }), t));
  owner.addEventListener('click', e => {
    const o = e.target.closest('[role=option]');
    if (!o) return;
    for (const s of owner.querySelectorAll('[aria-selected=true]')) s.setAttribute('aria-selected', 'false');
    o.setAttribute('aria-selected', 'true');
    changed('ownerDrawnList', o.textContent);
  });
  row(page, 'Owner-drawn list', owner, false);

  // Painted buttons: a canvas drawing three buttons, with no accessibility for them.
  const painted = el('canvas', { id: 'paintedButtons', width: 300, height: 32, class: 'control' });
  const labels = ['One', 'Two', 'Three'];
  const draw = (canvas, texts) => {
    const g = canvas.getContext('2d');
    g.font = '13px Segoe UI';
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    const w = canvas.width / texts.length;
    texts.forEach((t, i) => {
      g.fillStyle = '#e1e1e1'; g.fillRect(i * w + 2, 2, w - 4, canvas.height - 4);
      g.strokeStyle = '#888'; g.strokeRect(i * w + 2.5, 2.5, w - 5, canvas.height - 5);
      g.fillStyle = '#000'; g.fillText(t, i * w + w / 2, canvas.height / 2);
    });
  };
  draw(painted, labels);
  painted.addEventListener('click', e => {
    const i = Math.floor(e.offsetX / (painted.clientWidth / 3));
    if (labels[i]) Fx.log('painted ' + labels[i]);
  });
  page.append(el('div', { class: 'row' }, el('span', { class: 'label' }, 'Painted buttons'), painted));

  // Virtual buttons: a canvas whose accessibility (its fallback content) reports three pressable
  // children that have no box of their own on the page.
  const virt = el('canvas', { id: 'virtualButtons', width: 300, height: 32, class: 'control', role: 'group', 'aria-label': 'Virtual buttons' });
  for (let n = 1; n <= 3; n++) virt.append(el('button', { onclick: () => Fx.log('virtual ' + n) }, 'Virtual ' + n));
  draw(virt, ['Virtual 1', 'Virtual 2', 'Virtual 3']);
  virt.addEventListener('click', e => {
    if (e.target !== virt) return;
    const i = Math.floor(e.offsetX / (virt.clientWidth / 3));
    if (i >= 0 && i < 3) Fx.log('virtual ' + (i + 1));
  });
  page.append(el('div', { class: 'row' }, el('span', { class: 'label' }, 'Virtual buttons'), virt));

  const icon = el('button', { id: 'iconButton', class: 'control', style: 'width:40px;height:32px;padding:0' });
  icon.innerHTML = '<svg width="16" height="16" viewBox="0 0 16 16"><circle cx="8" cy="8" r="7" fill="steelblue"/></svg>';
  icon.addEventListener('click', () => Fx.log('icon button'));
  page.append(el('div', { class: 'row' }, el('span', { class: 'label' }, 'Icon-only button'), icon));

  row(page, 'Duplicate (left)', el('button', { id: 'applyLeft', class: 'control', onclick: () => Fx.log('apply left') }, 'Apply'), false);
  row(page, 'Duplicate (right)', el('button', { id: 'applyRight', class: 'control', onclick: () => Fx.log('apply right') }, 'Apply'), false);
  row(page, 'Disabled', el('button', { id: 'disabledButton', class: 'control', disabled: true, onclick: () => Fx.log('disabled clicked') }, 'Disabled action'), false);
  row(page, 'Hidden', el('button', { id: 'hiddenButton', class: 'control', hidden: true }, 'Hidden action'), false);
  // A mnemonic: the access key (Alt+S), its letter underlined.
  const mnemonic = el('button', { id: 'mnemonicButton', class: 'control', accesskey: 's', onclick: () => Fx.log('save settings') });
  mnemonic.innerHTML = '<u>S</u>ave settings';
  row(page, 'Mnemonic', mnemonic, false);
}

function windowsPage(page) {
  const opener = (label, text, id, action) => row(page, label, el('button', { id, class: 'control', style: 'width:200px', onclick: action }, text));
  // Other windows are host windows, as in an Electron app (a BrowserWindow each).
  opener('Modeless', 'Open tool window', 'openModeless', () => Fx.send({ t: 'open-tool' }));
  opener('MDI', 'Open documents', 'openMdi', () => Fx.send({ t: 'open-documents' }));
  // The system message box, shown by the host (Electron's dialog.showMessageBox).
  opener('Message box', 'Ask a question', 'openMessageBox', async () => {
    const r = await Fx.messageBox('Discard the changes?', 'UIA Fixture', 'YesNo');
    changed('messageBox', r);
  });
  opener('Color dialog', 'Choose color', 'openColor', () => Fx.send({ t: 'color' }));
  Fx.on('color-result', m => changed('color', m.result));
  opener('Font dialog', 'Choose font', 'openFont', () => Fx.send({ t: 'font' }));
  Fx.on('font-result', m => changed('font', m.result));

  // A pane with its own context menu.
  const target = el('div', { id: 'contextTarget', role: 'region', 'aria-label': 'Context menu target', class: 'control', tabindex: 0 });
  const host = el('div', { class: 'menu-host', style: 'position:relative' }, target);
  const menu = el('div', { role: 'menu', id: 'contextMenu', 'aria-label': 'Context menu', hidden: true },
    el('button', { role: 'menuitem', id: 'contextCopy' }, 'Copy value'),
    el('button', { role: 'menuitem', id: 'contextReset' }, 'Reset'));
  host.append(menu);
  target.addEventListener('contextmenu', e => {
    e.preventDefault();
    closeMenus();
    const r = target.getBoundingClientRect();
    const x = e.clientX > 0 || e.clientY > 0 ? e.clientX - r.left : 10;
    const y = e.clientX > 0 || e.clientY > 0 ? e.clientY - r.top : 10;
    menu.style.left = x + 'px';
    menu.style.top = y + 'px';
    menu.hidden = false;
    const first = menu.querySelector('[role=menuitem]');
    if (first) first.focus({ preventScroll: true });
  });
  document.addEventListener('click', e => { if (!menu.contains(e.target)) menu.hidden = true; }, true);
  menu.addEventListener('click', () => { setTimeout(() => { menu.hidden = true; }, 0); });
  page.append(el('div', { class: 'row', style: 'align-items:flex-start' }, el('span', { class: 'label' }, 'Context menu'), host));
}

// ------------------------------------------------------------------ the tab control

const kinds = [
  ['Text', 'textPage', textPage], ['Choices', 'choicesPage', choicesPage], ['Dates', 'datesPage', datesPage],
  ['Lists', 'listsPage', listsPage], ['Grid', 'gridPage', gridPage], ['Properties', 'propertiesPage', propertiesPage],
  ['Scrolling', 'scrollPage', scrollPage], ['Odd', 'oddPage', oddPage], ['Windows', 'windowsPage', windowsPage],
];
const tablist = $('kinds');
const tabHost = $('kindsHost');
const tabs = [], panels = [];
let current = 0;
function selectKind(i) {
  tabs.forEach((t, j) => { t.setAttribute('aria-selected', String(i === j)); t.tabIndex = i === j ? 0 : -1; });
  panels.forEach((p, j) => { p.hidden = i !== j; });
  if (i !== current) { current = i; changed('kinds', kinds[i][0]); }
}
kinds.forEach(([title, id, build], i) => {
  const tab = el('button', { role: 'tab', id: id + 'Tab', 'aria-controls': id, onclick: () => selectKind(i) }, title);
  const panel = el('div', { role: 'tabpanel', id, class: 'tabpanel', 'aria-labelledby': id + 'Tab' });
  build(panel);
  tablist.append(tab);
  tabHost.append(panel);
  tabs.push(tab);
  panels.push(panel);
});
selectKind(0);
Fx.ready();
