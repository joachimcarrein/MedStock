// Medication form helpers. Delegated listeners, registered once (hx-boost re-runs this script on navigation).
(function () {
  if (window.medstockEdit) return;
  window.medstockEdit = true;
  function form() { return document.querySelector('form.med-form'); }

  function syncProfile() {
    var f = form(); if (!f) return;
    var sel = f.querySelector('#profile-select');
    var box = f.querySelector('.new-profile');
    if (sel && box) box.hidden = sel.value !== 'new';
  }

  function checked(f, name) { var r = f.querySelector('[name="' + name + '"]:checked'); return r ? r.value : ''; }
  function num(f, name) { var i = f.querySelector('[name="' + name + '"]'); return i ? parseInt(i.value, 10) : NaN; }

  // The start date: "every N days/weeks" from N = 2, and always with a stop period (first dose of the current cycle).
  function syncEvery() {
    var f = form(); if (!f) return;
    var from = f.querySelector('.every-from');
    if (!from) return;
    var mode = checked(f, 'Input.UsageMode');
    var rhythm = checked(f, 'Input.Rhythm');
    var every = num(f, 'Input.Every') > 1;
    from.hidden = !(mode === 'Weekly' ? every : mode === 'PerDay' && (rhythm === 'cycle' || (rhythm === 'every' && every)));
    syncPreview(f, mode === 'PerDay' && rhythm === 'cycle');
  }

  // Stop period: where the cycle stands today, so a wrong start date or wrong numbers show before saving.
  function syncPreview(f, cycle) {
    var p = f.querySelector('[data-cycle-preview]'); if (!p) return;
    var on = num(f, 'Input.CycleOnDays'), off = num(f, 'Input.CycleOffDays');
    var fromValue = (f.querySelector('[name="Input.EveryFrom"]') || {}).value;
    if (!cycle || !(on > 0) || !(off > 0) || !fromValue) { p.textContent = ''; return; }
    var DAY = 86400000;
    var now = new Date();
    var today = Date.UTC(now.getFullYear(), now.getMonth(), now.getDate());
    var parts = fromValue.split('-');
    var anchor = Date.UTC(+parts[0], +parts[1] - 1, +parts[2]);
    if (isNaN(anchor)) { p.textContent = ''; return; }
    var len = on + off;
    var day = ((Math.round((today - anchor) / DAY) % len) + len) % len;
    var fmt = function (t) {
      return new Date(t).toLocaleDateString(p.dataset.lang || undefined, { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' });
    };
    var fill = function (s, args) { return s.replace(/\{(\d)\}/g, function (_, k) { return args[+k]; }); };
    var restart = today + (len - day) * DAY;
    p.textContent = day >= on
      ? fill(p.dataset.off, [day - on + 1, off, fmt(restart)])
      : fill(p.dataset.on, [day + 1, on, fmt(today + (on - day) * DAY), fmt(restart - DAY), fmt(restart)]);
  }

  // Intake moment rows are bound as Input.Moments[i]; keep the indexes contiguous after adding or removing a row.
  function renumber(list) {
    list.querySelectorAll('[data-moment]').forEach(function (row, i) {
      row.querySelectorAll('input').forEach(function (input) {
        input.name = input.name.replace(/Moments\[\d+\]/, 'Moments[' + i + ']');
      });
    });
    document.dispatchEvent(new Event('medstock:moments'));
  }

  function sync() { syncProfile(); syncEvery(); }

  document.addEventListener('change', function (e) {
    if (e.target.id === 'profile-select') syncProfile();
    if (/^Input\.(UsageMode|Rhythm|EveryFrom)$/.test(e.target.name)) syncEvery();
  });
  document.addEventListener('input', function (e) {
    if (/^Input\.(Every|EveryFrom|CycleOnDays|CycleOffDays)$/.test(e.target.name)) syncEvery();
  });
  document.addEventListener('click', function (e) {
    var f = form(); if (!f || !f.contains(e.target)) return;
    if (e.target.id === 'same-every-day') {
      var days = f.querySelectorAll('.weekday');
      var v = '';
      days.forEach(function (d) { if (!v && d.value) v = d.value; });
      days.forEach(function (d) { d.value = v; });
      return;
    }
    var list = f.querySelector('[data-moments]');
    if (e.target.closest('[data-moment-add]')) {
      var rows = list.querySelectorAll('[data-moment]');
      var row = rows[rows.length - 1].cloneNode(true);
      row.querySelectorAll('input').forEach(function (input) { input.value = ''; });
      list.appendChild(row);
      renumber(list);
      row.querySelector('input').focus();
      return;
    }
    var remove = e.target.closest('[data-moment-remove]');
    if (remove) {
      var row = remove.closest('[data-moment]');
      if (list.querySelectorAll('[data-moment]').length > 1) {
        var error = row.nextElementSibling;
        if (error && error.classList.contains('error')) error.remove();
        row.remove();
      } else {
        row.querySelectorAll('input').forEach(function (input) { input.value = ''; });
      }
      renumber(list);
    }
  });
  document.addEventListener('DOMContentLoaded', sync);
  document.addEventListener('htmx:load', sync);
  sync();
})();
