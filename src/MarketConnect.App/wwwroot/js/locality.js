(function () {
    const town = document.querySelector('input[list="towns"]');
    if (!town) return;
    let pending;
    town.addEventListener('input', () => {
        clearTimeout(pending);
        const value = town.value.trim();
        const choices = document.getElementById('towns');
        if (!choices) return;
        choices.replaceChildren();
        const errorEl = document.getElementById('town-error');
        if (errorEl) {
            errorEl.textContent = '';
            errorEl.removeAttribute('role');
            errorEl.hidden = true;
        }
        if (value.length < 2) return;
        pending = setTimeout(async () => {
            try {
                const response = await fetch('/Suggestions?term=' + encodeURIComponent(value));
                if (!response.ok) throw new Error();
                const names = await response.json();
                if (town.value.trim() === value) {
                    choices.replaceChildren(...names.map(name => new Option(name, name)));
                    const count = names.length;
                    const message = count === 0
                        ? 'No matching towns found.'
                        : count === 1
                            ? '1 town suggestion available.'
                            : `${count} town suggestions available.`;
                    window.announceStatus?.(message, 'polite');
                }
            } catch {
                if (errorEl && town.value.trim() === value) {
                    errorEl.setAttribute('role', 'alert');
                    errorEl.hidden = false;
                    errorEl.textContent = 'Suggestions unavailable. Type the town again to retry.';
                }
            }
        }, 150);
    });
})();
