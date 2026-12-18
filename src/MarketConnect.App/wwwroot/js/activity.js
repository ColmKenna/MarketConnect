(function () {
    const form = document.getElementById('seen');
    if (!form) return;
    window.addEventListener('load', async () => {
        try {
            const response = await fetch('/Activity', { method: 'POST', body: new FormData(form) });
            if (!response.ok) throw new Error();
            const link = document.querySelector('header a[href="/Activity"]');
            if (link) link.textContent = 'Activity (' + await response.json() + ')';
        } catch {
            const updated = document.querySelector('#updated');
            if (updated) updated.textContent = 'Could not mark entries seen. Reload to retry.';
        }
    });
})();
