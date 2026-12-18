function confirmDelete(form) {
    const input = form.querySelector('#deleteConfirmInput');
    if (input.value !== 'DELETE') {
        alert('You must type DELETE to confirm.');
        return false;
    }

    return true;
}

document.addEventListener('submit', event => {
    const form = event.target?.closest?.('form[data-confirm-delete-form]');
    if (form && !confirmDelete(form)) {
        event.preventDefault();
    }
});

document.addEventListener('DOMContentLoaded', () => {
    wireQueryStringTabs(document.getElementById('user-details-tabs'), 'overview');
});
