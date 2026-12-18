(function () {
    try {
        if (localStorage.getItem('admin_sidebar_collapsed') === 'true') {
            document.body.classList.add('collapsed');
        }
    } catch (e) {
    }
})();
