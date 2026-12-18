function addUriRow(containerId, inputName, placeholder) {
    const container = document.getElementById(containerId);
    const div = document.createElement('div');
    div.className = 'uri-input-row';
    div.style.display = 'flex';
    div.style.gap = '8px';
    div.style.marginBottom = '8px';

    const label = inputName.includes('PostLogout') ? 'Post-logout redirect URI' :
                  inputName.includes('Cors') ? 'Allowed CORS origin' : 'Redirect URI';

    // _UriInputSection names the group's single validation message after the
    // container, so an added row can describe itself the same way the server
    // rendered rows do.
    const errorId = `${containerId}-error`;
    const describedBy = document.getElementById(errorId) ? ` aria-describedby="${errorId}"` : '';

    div.innerHTML = `
        <input type="url" name="${inputName}" class="form-control" placeholder="${placeholder}" aria-label="${label}"${describedBy} />
        <button type="button" class="btn-danger btn-sm" onclick="removeUriRow(this)" aria-label="Remove URI">&times;</button>
    `;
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
