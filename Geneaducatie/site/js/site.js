/* Geneaducatie.nl: the header bar with the faces, text size, reading aloud, and the order form's checks.
   Taken from the approved mock (mock/index.html). Everything works without it; this only adds to the pages. */
(function () {
"use strict";

/* ---------- The header bar: Mom's choice from bovenbalk.html (2026-12-06): idea B "Speels", her gradient
   as sent (green left, yellow right) and the photos at 70% on that page's size slider. ---------- */

/* One puzzle piece in a 40x40 cell: knobs on top and right, sockets on bottom and left.
   Its outline spans x 0..46, y -6..40. */
var PZ = "M0 0h14a6 6 0 1 1 12 0h14v14a6 6 0 1 1 0 12v14h-14a6 6 0 1 0-12 0h-14v-14a6 6 0 1 0 0-12z";

/* portretten.webp: 42 sepia portraits of 200x200, six to a row. */
var COUNT = 42, COLS = 6, ROWS = Math.ceil(COUNT / COLS), TILE = 200;
/* How wide a photo is drawn behind its piece, in the piece's own units: 68 at 100% on the slider, so 70% is
   47.6, just over the piece (46). The paper colour behind it fills any edge. */
var PHOTO = 68 * 0.70, PAPER = "#efd8a8";
var EVERY = 6000, FADE = 1600;            // a face changes every 6 s ("rustig") and fades over 1.6 s

var bar = document.getElementById("bar");
var order = [], holes = [], st = null, onScreen = true, still = false, nextAt = 0;

function shuffle() {
  order = [];
  for (var n = 0; n < COUNT; n++) { order.push(n); }
  for (var i = order.length - 1; i > 0; i--) {
    var j = Math.floor(Math.random() * (i + 1)), t = order[i];
    order[i] = order[j]; order[j] = t;
  }
}

function rng(seed) {
  return function () { seed = (seed * 9301 + 49297) % 233280; return seed / 233280; };
}

/* Tile t of portretten.webp, as a square of the given size centred on (cx, cy). */
function photo(t, cx, cy, size) {
  var c = t % COLS, r = Math.floor(t / COLS);
  return '<svg x="' + (cx - size / 2) + '" y="' + (cy - size / 2) + '" width="' + size + '" height="' + size + '"' +
    ' viewBox="' + (c * TILE + 2) + ' ' + (r * TILE + 2) + ' ' + (TILE - 4) + ' ' + (TILE - 4) + '">' +
    '<image href="portretten.webp" width="' + COLS * TILE + '" height="' + ROWS * TILE + '"/></svg>';
}

/* Pieces in different sizes, a little askew, as if just tipped onto the table. A piece turns by rot; its photo
   follows only the small tilt, so a face is never sideways or upside down. */
function layout(AW, AH) {
  var out = [], r = rng(7), x = AH * 0.2;
  for (;;) {
    var s = AH * (0.5 + 0.22 * r()), k = s / 46;
    var reach = 0.63 * s;                     // half the size of a turned piece
    var cx = x + reach;
    if (cx + reach > AW - AH * 0.15) { break; }
    var cy = AH / 2 + (r() - 0.5) * 2 * Math.max(0, AH / 2 - reach);
    var tilt = Math.round(r() * 36 - 18);
    var rot = tilt + 90 * Math.floor(r() * 4);
    out.push({
      piece: "translate(" + cx + " " + cy + ") rotate(" + rot + ") scale(" + k + ") translate(-23 -17)",
      cx: cx, cy: cy, size: PHOTO * k, cover: 48 * k, tilt: tilt
    });
    x = cx + reach + s * (0.25 + 0.35 * r());
  }
  return out;
}

/* Which portraits show (shown[i] is hole i's tile) and which wait their turn (queue, longest-waiting first). */
function fill(count) {
  if (!st) { st = { shown: [], queue: order.slice(), last: -1 }; }
  while (st.shown.length < count && st.queue.length) { st.shown.push(st.queue.shift()); }
  while (st.shown.length > count) { st.queue.unshift(st.shown.pop()); }
}

/* One hole (not the one changed last) fades over to the portrait that has waited longest. */
function swap() {
  if (!st || !holes.length || !st.queue.length) { return; }
  var i;
  do { i = Math.floor(Math.random() * holes.length); } while (holes.length > 1 && i === st.last);
  st.last = i;
  var h = holes[i], next = st.queue.shift();
  st.queue.push(st.shown[i]);
  st.shown[i] = next;
  var box = bar.querySelector('.face[data-i="' + i + '"]');
  if (!box) { return; }
  box.insertAdjacentHTML("beforeend", '<g class="fade" style="opacity:0">' + photo(next, h.cx, h.cy, h.size) + '</g>');
  var g = box.lastElementChild;
  requestAnimationFrame(function () { requestAnimationFrame(function () { g.style.opacity = "1"; }); });
  setTimeout(function () { while (box.firstElementChild && box.firstElementChild !== g) { box.firstElementChild.remove(); } }, FADE + 200);
}

/* Draws the bar: the gradient across its whole width (behind the name too), with the photos in the .art part. */
function build() {
  var art = bar.querySelector(".art");
  var W = bar.clientWidth, H = bar.clientHeight;
  var ax = art.offsetLeft, ay = art.offsetTop, AW = art.clientWidth, AH = art.clientHeight;
  if (!W || !H || !AW || !AH) { return; }
  holes = layout(AW, AH);
  fill(holes.length);
  var at = "translate(" + ax + " " + ay + ")";
  var pic = function (h, i) {
    var turn = ' transform="rotate(' + h.tilt + ' ' + h.cx + ' ' + h.cy + ')"';
    return '<rect x="' + (h.cx - h.cover / 2) + '" y="' + (h.cy - h.cover / 2) + '" width="' + h.cover + '" height="' + h.cover + '" fill="' + PAPER + '"' + turn + '/>' +
      '<g class="face" data-i="' + i + '"' + turn + '>' + photo(st.shown[i], h.cx, h.cy, h.size) + '</g>';
  };
  var defs = '<defs><linearGradient id="barg" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="' + W + '" y2="0">' +
    '<stop offset="0" stop-color="#009933"/><stop offset="1" stop-color="#ffff99"/></linearGradient>' +
    '<filter id="bars" x="-5%" y="-5%" width="110%" height="110%"><feDropShadow dx="0" dy="1.5" stdDeviation="2" flood-color="#1c1307" flood-opacity="0.6"/></filter>' +
    '<mask id="barm" maskUnits="userSpaceOnUse" x="0" y="0" width="' + W + '" height="' + H + '">' +
    '<rect width="' + W + '" height="' + H + '" fill="#fff"/><g transform="' + at + '">' +
    holes.map(function (h) { return '<path d="' + PZ + '" transform="' + h.piece + '" fill="#000"/>'; }).join("") +
    '</g></mask></defs>';
  var rims = holes.map(function (h) {
    return '<path d="' + PZ + '" transform="' + h.piece + '" fill="none" stroke="rgba(255,255,255,0.35)" stroke-width="1.2" vector-effect="non-scaling-stroke"/>';
  }).join("");
  var body = '<g transform="' + at + '">' + holes.map(pic).join("") + '</g>' +
    '<g filter="url(#bars)"><rect width="' + W + '" height="' + H + '" fill="url(#barg)" mask="url(#barm)"/></g>' +
    '<g transform="' + at + '">' + rims + '</g>';
  var old = bar.querySelector(":scope > svg");
  if (old) { old.remove(); }
  bar.insertAdjacentHTML("afterbegin", '<svg width="' + W + '" height="' + H + '" viewBox="0 0 ' + W + ' ' + H + '" aria-hidden="true">' + defs + body + '</svg>');
}

shuffle();
new ResizeObserver(function () { build(); }).observe(bar);
new IntersectionObserver(function (entries) { onScreen = entries[0].isIntersecting; }).observe(bar);

/* Twice a second: when it is time, one face changes, on a slightly uneven beat. Not while stopped,
   scrolled away or in a hidden tab. */
setInterval(function () {
  var now = Date.now();
  if (still || document.hidden || !onScreen || !st) { return; }
  if (!nextAt) { nextAt = now + EVERY * (0.3 + 0.7 * Math.random()); return; }
  if (now >= nextAt) { swap(); nextAt = now + EVERY * (0.85 + 0.3 * Math.random()); }
}, 500);

/* "Foto's stilzetten" (WCAG 2.2.2: moving content longer than 5 s can be stopped). Stopped from the start for
   whoever set "reduce motion" on their computer; the choice is remembered. */
var pauseBtn = document.getElementById("photoPause");
function setStill(v) {
  still = v;
  pauseBtn.setAttribute("aria-pressed", String(v));
  try { localStorage.setItem("geneaducatie-stil", v ? "1" : "0"); } catch (e) { /* storage may be blocked */ }
}
pauseBtn.addEventListener("click", function () { setStill(!still); });
var calm = !!(window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches);
try { var savedStill = localStorage.getItem("geneaducatie-stil"); if (savedStill) { calm = savedStill === "1"; } } catch (e) { /* keep it */ }
setStill(calm);

/* Draw once more when the photo sheet has loaded and decoded, or some holes stay empty or faint. */
var sheet = new Image();
sheet.onload = function () {
  var again = function () { build(); };
  if (sheet.decode) { sheet.decode().then(again, again); } else { again(); }
};
sheet.src = "portretten.webp";

/* ---------- Text size ---------- */
var sizes = { "1": "100%", "2": "112.5%", "3": "125%" };
var sizeButtons = Array.prototype.slice.call(document.querySelectorAll(".tool-btn[data-size]"));
function setSize(n) {
  document.documentElement.style.fontSize = sizes[n] || "100%";
  sizeButtons.forEach(function (b) { b.setAttribute("aria-pressed", String(b.getAttribute("data-size") === n)); });
  try { localStorage.setItem("geneaducatie-size", n); } catch (e) { /* storage may be blocked */ }
}
sizeButtons.forEach(function (b) {
  b.addEventListener("click", function () { setSize(b.getAttribute("data-size")); });
});
try { var saved = localStorage.getItem("geneaducatie-size"); if (saved) { setSize(saved); } } catch (e) { /* ignore */ }

/* ---------- Read aloud (the browser's own speech) ---------- */
var readBtn = document.getElementById("readAloud");
var readLabel = readBtn.querySelector("span");
/* A Dutch voice, a woman's when the device has one. Browsers only offer the voices of the device itself
   (Firefox on Windows: only "Frank", a man). Known women's voices first (Edge: Colette, Fenna; Chrome:
   Google Nederlands; Apple: Claire), then any Dutch voice that isn't a known man's, then Flemish. Never a
   foreign voice: that reads Dutch as broken English. */
var WOMEN = /colette|fenna|google nederlands|claire|ellen|dena|hanna|lotte|female|vrouw/i;
var MEN = /frank|maarten|xander|arnaud|\bmale\b|\bman\b|guy/i;
function pickVoice() {
  var all = window.speechSynthesis.getVoices();
  var nl = all.filter(function (v) { return /^nl[-_]NL/i.test(v.lang); });
  var be = all.filter(function (v) { return /^nl[-_]BE/i.test(v.lang); });
  function natural(v) { return /natural|online|premium|enhanced/i.test(v.name) ? 0 : 1; }
  function best(list) { return list.slice().sort(function (a, b) { return natural(a) - natural(b); })[0]; }
  return best(nl.filter(function (v) { return WOMEN.test(v.name); }))
    || best(nl.filter(function (v) { return !MEN.test(v.name); }))
    || best(be.filter(function (v) { return WOMEN.test(v.name); }))
    || best(nl) || best(be) || null;
}
var readTurn = 0;
function stopReading() {
  readTurn++;
  if (window.speechSynthesis) { window.speechSynthesis.cancel(); }
  readLabel.textContent = "Lees voor";
}
/* Some browsers (Brave) hand out their voices a moment after the page asks: wait for them. */
function withVoices(done) {
  if (window.speechSynthesis.getVoices().length) { done(); return; }
  var finished = false;
  function go() { if (!finished) { finished = true; done(); } }
  window.speechSynthesis.addEventListener("voiceschanged", go, { once: true });
  setTimeout(go, 1500);
}
if ("speechSynthesis" in window) {
  readBtn.hidden = false;
  window.speechSynthesis.getVoices();                  /* Chrome loads its voices on the first ask */
  window.addEventListener("pagehide", function () { window.speechSynthesis.cancel(); });
  readBtn.addEventListener("click", function () {
    if (window.speechSynthesis.speaking || readLabel.textContent !== "Lees voor") { stopReading(); return; }
    readLabel.textContent = "Even geduld…";
    var turn = ++readTurn;
    withVoices(function () {
      if (turn !== readTurn) { return; }
      var voice = pickVoice();
      if (!voice) {
        readLabel.textContent = "Lees voor";
        alert("Deze browser heeft geen Nederlandse voorleesstem. In Google Chrome of Microsoft Edge werkt voorlezen wel.");
        return;
      }
      var u = new SpeechSynthesisUtterance(document.querySelector(".content").innerText);
      u.voice = voice;
      u.lang = voice.lang;
      u.rate = 0.9;
      u.onend = function () { readLabel.textContent = "Lees voor"; };
      readLabel.textContent = "Stop voorlezen";
      window.speechSynthesis.speak(u);
    });
  });
}

/* ---------- Order form: the same checks as the server, before sending (the server checks again) ---------- */
var orderForm = document.getElementById("orderForm");
if (orderForm) {
  var val = function (id) { return document.getElementById(id).value.trim(); };
  var setError = function (input, msg) {
    var field = input.closest(".field");
    var old = field.querySelector(".field-error");
    if (old) { old.remove(); }
    input.removeAttribute("aria-invalid");
    var hintId = input.id + "Hint";
    if (document.getElementById(hintId)) { input.setAttribute("aria-describedby", hintId); } else { input.removeAttribute("aria-describedby"); }
    if (!msg) { return; }
    var p = document.createElement("p");
    p.className = "field-error";
    p.id = input.id + "Error";
    p.textContent = msg;
    input.before(p);
    input.setAttribute("aria-invalid", "true");
    input.setAttribute("aria-describedby", ((input.getAttribute("aria-describedby") || "") + " " + p.id).trim());
  };
  orderForm.addEventListener("submit", function (e) {
    var email = val("fEmail");
    var checks = [
      ["fVoornaam", val("fVoornaam") ? "" : "Vul je voornaam of voorletters in."],
      ["fAchternaam", val("fAchternaam") ? "" : "Vul je achternaam in."],
      ["fEmail", !email ? "Vul je e-mailadres in." : (/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email) ? "" : "Dit e-mailadres klopt niet. Het ziet eruit als naam@voorbeeld.nl.")],
      ["fEmail2", !val("fEmail2") ? "Vul je e-mailadres nog een keer in." : (val("fEmail2").toLowerCase() === email.toLowerCase() ? "" : "De twee e-mailadressen zijn niet hetzelfde.")],
      ["fTelefoon", !val("fTelefoon") || /^\+?[0-9 ()\-.]{6,25}$/.test(val("fTelefoon")) ? "" : "Dit telefoonnummer klopt niet. Gebruik alleen cijfers, bijvoorbeeld 0318 123456."]
    ];
    var summary = document.getElementById("orderErrors");
    var list = summary.querySelector("ul");
    list.innerHTML = "";
    checks.forEach(function (c) {
      var input = document.getElementById(c[0]);
      setError(input, c[1]);
      if (c[1]) {
        var li = document.createElement("li");
        var a = document.createElement("a");
        a.href = "#" + c[0];
        a.textContent = c[1];
        li.appendChild(a);
        list.appendChild(li);
      }
    });
    if (list.children.length) { e.preventDefault(); summary.hidden = false; summary.focus(); }
  });
}
/* Error links jump to their field and put the cursor in it */
document.addEventListener("click", function (e) {
  var a = e.target.closest ? e.target.closest('.error-summary a[href^="#f"]') : null;
  if (!a) { return; }
  var input = document.getElementById(a.getAttribute("href").slice(1));
  if (input) { e.preventDefault(); input.focus(); }
});
/* One click is enough: a second click on a send button while the page loads does nothing */
Array.prototype.forEach.call(document.querySelectorAll("form.step"), function (form) {
  form.addEventListener("submit", function (e) {
    if (e.defaultPrevented) { return; }
    if (form.dataset.sending) { e.preventDefault(); return; }
    form.dataset.sending = "1";
  });
});
/* Back to a form from the browser's memory: it may be sent again */
window.addEventListener("pageshow", function () {
  Array.prototype.forEach.call(document.querySelectorAll("form.step"), function (form) { delete form.dataset.sending; });
});
/* After an error from the server, the message gets the focus, so a screen reader reads it first */
var serverError = document.querySelector(".error-summary:not([hidden])");
if (serverError) { serverError.focus(); }

/* ---------- Back to top ---------- */
var toTop = document.getElementById("toTop");
window.addEventListener("scroll", function () { toTop.classList.toggle("show", window.scrollY > 600); });
toTop.addEventListener("click", function () { window.scrollTo(0, 0); });

/* ---------- Old addresses (#/boeken from the old site) lead to the new pages ---------- */
var OLD = { "/home": "index.php", "/boeken": "bestellen.php", "/downloads": "downloads.php",
            "/familysearch": "familysearch.php", "/contact": "contact.php" };
if (location.hash.indexOf("#/") === 0 && OLD[location.hash.slice(1)]) {
  location.replace(OLD[location.hash.slice(1)]);
}
})();
