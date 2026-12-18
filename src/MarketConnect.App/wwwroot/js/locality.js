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
        if (value.length < 2) return;
        pending = setTimeout(async () => {
            const errorEl = document.getElementById('town-error');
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
                if (errorEl) errorEl.textContent = '';
            } catch {
                if (errorEl) errorEl.textContent = 'Suggestions unavailable. Type the town again to retry.';
            }
        }, 150);
    });
})();
