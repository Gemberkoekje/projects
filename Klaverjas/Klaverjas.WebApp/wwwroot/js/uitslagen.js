// Alle uitslagen: the Punten/Pitten buttons, the grid opening at the newest evenings, and a picked name
// showing at once. Without this script both sheets show one under the other and "Tonen" picks a name.
(function () {
  'use strict';

  document.querySelectorAll('[data-zonder-script]').forEach(function (b) { b.hidden = true; });
  document.querySelectorAll('select[data-verzend]').forEach(function (s) {
    s.addEventListener('change', function () { s.form.submit(); });
  });

  function nieuwsteInBeeld() {
    document.querySelectorAll('.alles-scroll').forEach(function (x) { x.scrollLeft = x.scrollWidth; });
  }

  var knoppen = document.querySelector('[data-knoppen]');
  if (knoppen) {
    var toon = function (blad) {
      document.querySelectorAll('[data-blad]').forEach(function (b) { b.hidden = b.dataset.blad !== blad; });
      knoppen.querySelectorAll('[data-tab]').forEach(function (k) { k.setAttribute('aria-pressed', String(k.dataset.tab === blad)); });
      nieuwsteInBeeld();
    };
    knoppen.hidden = false;
    knoppen.querySelectorAll('[data-tab]').forEach(function (k) {
      k.addEventListener('click', function () { toon(k.dataset.tab); });
    });
    toon('punten');
  }
})();
