// The invite link on the profile page: "Kopiëren" puts it on the clipboard, "Delen" opens the
// phone's share sheet. "Delen" only shows where the browser can share; elsewhere copying is enough.
(() => {
    document.querySelectorAll('[data-kopieer]').forEach(knop => {
        knop.addEventListener('click', async () => {
            const veld = document.getElementById(knop.dataset.kopieer);
            try {
                await navigator.clipboard.writeText(veld.value);
            } catch {
                veld.select();
                document.execCommand('copy');
            }
            const tekst = knop.textContent;
            knop.textContent = 'Gekopieerd!';
            setTimeout(() => { knop.textContent = tekst; }, 1600);
        });
    });

    document.querySelectorAll('[data-deel]').forEach(knop => {
        if (!navigator.share) {
            return;
        }
        knop.hidden = false;
        knop.addEventListener('click', () => {
            const veld = document.getElementById(knop.dataset.deel);
            navigator.share({ title: 'Kluskat', text: 'Doe je mee met Kluskat?', url: veld.value }).catch(() => { });
        });
    });
})();
