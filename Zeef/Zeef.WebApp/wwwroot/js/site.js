// Two small touches; every page works without them.
// - data-bevestig="…" on a button: ask first (cancel, release, delete).
// - data-bezig="…" on a form: while it is sent, disable its buttons and say what is happening
//   (a search waits for the slowest indexer).
document.addEventListener("click", (event) => {
    const knop = event.target.closest("[data-bevestig]");
    if (knop && !window.confirm(knop.dataset.bevestig)) {
        event.preventDefault();
    }
});

document.addEventListener("submit", (event) => {
    const formulier = event.target;
    if (!formulier.dataset.bezig) {
        return;
    }

    const melding = formulier.querySelector("[data-bezig-tekst]");
    if (melding) {
        melding.textContent = formulier.dataset.bezig;
        melding.hidden = false;
    }

    // After the submit has started, so the button's own name and value still go along.
    setTimeout(() => formulier.querySelectorAll("button").forEach((b) => { b.disabled = true; }), 0);
});
