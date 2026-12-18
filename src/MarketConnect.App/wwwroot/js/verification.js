(function () {
    for (const input of document.querySelectorAll('input[type=file]')) {
        const errorId = input.dataset.errorTarget;
        const errorEl = errorId ? document.getElementById(errorId) : null;
        const validateFiles = () => {
            const invalid = input.files.length > 3 || [...input.files].some(f => !f.size || f.size > 10485760 ||
                !['image/jpeg', 'image/png', 'application/pdf'].includes(f.type));
            if (invalid) {
                if (errorEl) {
                    errorEl.setAttribute('role', 'alert');
                    errorEl.hidden = false;
                    errorEl.textContent = 'Choose up to three JPEG, PNG or PDF files, 10 MB each.';
                }
                input.setAttribute('aria-invalid', 'true');
                if (errorId) {
                    const tokens = (input.getAttribute('aria-describedby') || '').split(/\s+/).filter(Boolean);
                    if (!tokens.includes(errorId)) {
                        tokens.push(errorId);
                        input.setAttribute('aria-describedby', tokens.join(' '));
                    }
                }
            } else {
                if (errorEl) {
                    errorEl.textContent = '';
                    errorEl.removeAttribute('role');
                    errorEl.hidden = true;
                }
                input.removeAttribute('aria-invalid');
                if (errorId) {
                    const tokens = (input.getAttribute('aria-describedby') || '').split(/\s+/).filter(t => t && t !== errorId);
                    if (tokens.length) input.setAttribute('aria-describedby', tokens.join(' '));
                    else input.removeAttribute('aria-describedby');
                }
            }
            return !invalid;
        };
        input.addEventListener('change', validateFiles);
        input.form?.addEventListener('submit', (e) => {
            if (!validateFiles()) {
                e.preventDefault();
                input.focus();
            }
        });
    }
})();
