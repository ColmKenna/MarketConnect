(function () {
    document.querySelector('[data-discover-form]')?.addEventListener('submit', () => {
        const status = document.getElementById('searching');
        if (status) status.textContent = 'Searching nearby…';
    });
})();
