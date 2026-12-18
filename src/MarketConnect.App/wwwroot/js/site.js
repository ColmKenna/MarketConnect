(function () {
    const timers = new WeakMap();
    window.announceStatus = function (message, politeness) {
        if (!message) return;
        const region = document.getElementById(politeness === 'assertive' ? 'live-status-assertive' : 'live-status-polite');
        if (!region) return;
        const existing = timers.get(region);
        if (existing) clearTimeout(existing);
        region.textContent = '';
        timers.set(region, setTimeout(() => {
            region.textContent = message;
            timers.delete(region);
        }, 50));
    };
})();
