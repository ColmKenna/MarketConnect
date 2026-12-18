function addUriRow(containerId, inputName, placeholder, ariaLabel) {
    const container = document.getElementById(containerId);
    if (!container) {
        return;
    }

    const div = document.createElement('div');
    div.className = 'uri-input-row';

    const label = ariaLabel || (
        inputName.includes('PostLogout') ? 'Post-logout redirect URI' :
        inputName.includes('Cors') ? 'Allowed CORS origin' : 'Redirect URI'
    );

    const input = document.createElement('input');
    input.type = 'url';
    input.name = inputName;
    input.className = 'form-control';
    input.placeholder = placeholder;
    input.setAttribute('aria-label', label);

    // _UriInputSection names the group's single validation message after the
    // container, so an added row can describe itself the same way the server
    // rendered rows do.
    const errorId = `${containerId}-error`;
    if (document.getElementById(errorId)) {
        input.setAttribute('aria-describedby', errorId);
    }

    const removeButton = document.createElement('button');
    removeButton.type = 'button';
    removeButton.className = 'btn-danger btn-sm';
    removeButton.setAttribute('data-action', 'remove-uri-row');
    removeButton.setAttribute('aria-label', ariaLabel ? `Remove ${ariaLabel.toLowerCase()}` : 'Remove URI');
    removeButton.textContent = '\u00d7';

    div.appendChild(input);
    div.appendChild(removeButton);
    container.appendChild(div);
}

function removeUriRow(button) {
    const row = button.closest('.uri-input-row');
    if (!row) {
        return;
    }

    const section = row.closest('fieldset, .form-group');
    const nextInput = row.nextElementSibling?.querySelector('input');
    const prevInput = row.previousElementSibling?.querySelector('input');
    const addButton = section?.querySelector('.uri-add-btn');
    const focusTarget = nextInput || prevInput || addButton;

    if (focusTarget) {
        focusTarget.focus();
    }

    row.remove();
}

document.addEventListener('click', event => {
    const addButton = event.target?.closest?.('[data-action="add-uri-row"]');
    if (addButton) {
        addUriRow(
            addButton.dataset.containerId,
            addButton.dataset.inputName,
            addButton.dataset.placeholder,
            addButton.dataset.ariaLabel
        );
        return;
    }

    const removeButton = event.target?.closest?.('[data-action="remove-uri-row"]');
    if (removeButton) {
        removeUriRow(removeButton);
    }
});
