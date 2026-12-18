(function () {
    document.querySelector('[data-review-form]')?.addEventListener('submit', function (e) {
        var btn = this.querySelector('button[type=submit]');
        if (!btn || btn.disabled) { e.preventDefault(); return; }
        btn.disabled = true;
        btn.textContent = 'Saving...';
        window.announceStatus?.('Saving review...', 'polite');
    });
})();
