// Kept in step with the 768px media queries in admin.css and the mobile-breakpoint
// attributes on every <ck-responsive-table>. See the note in admin.css for the full set.
const MOBILE_BREAKPOINT = 768;

document.addEventListener('DOMContentLoaded', initializeAdminPage);

function initializeAdminPage() {
    const sidebar = initializeSidebar();

    initializeUserMenu();
    initializeTooltips(sidebar.burger);
    initializeScopeDeletionDialog();
    initializeDialogCloseButtons();
    initializeCopyButtons();
    initializeConfirmActions();
}

function initializeSidebar() {
    const storageKey = 'admin_sidebar_collapsed';
    const burger = document.getElementById('burger');
    const sidebar = document.getElementById('sidebar');

    if (!sidebar || !burger) {
        return {burger: null};
    }

    function isMobileViewport() {
        return window.innerWidth <= MOBILE_BREAKPOINT;
    }

    function syncSidebarState() {
        const isMobile = isMobileViewport();
        const isCollapsed = document.body.classList.contains('collapsed');
        const isExpanded = isMobile ? isCollapsed : !isCollapsed;
        const isHiddenOnMobile = isMobile && !isCollapsed;

        if (burger) {
            burger.setAttribute('aria-expanded', String(isExpanded));
        }

        if (sidebar) {
            sidebar.inert = isHiddenOnMobile;
            sidebar.toggleAttribute('inert', isHiddenOnMobile);
        }
    }

    function setCollapsed(collapsed) {
        document.body.classList.toggle('collapsed', collapsed);
        syncSidebarState();

        try {
            localStorage.setItem(storageKey, String(collapsed));
        } catch {
        }
    }

    try {
        if (localStorage.getItem(storageKey) === 'true') {
            document.body.classList.add('collapsed');
        }
    } catch {
    }

    syncSidebarState();

    if (burger) {
        burger.addEventListener('click', () => {
            setCollapsed(!document.body.classList.contains('collapsed'));
        });
    }

    window.addEventListener('resize', syncSidebarState);

    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || !isMobileViewport() || !document.body.classList.contains('collapsed')) {
            return;
        }

        const focusInOpenUserMenu = document.querySelector('#userMenu.open')?.contains(document.activeElement);
        setCollapsed(false);

        if (burger && !focusInOpenUserMenu) {
            burger.focus();
        }
    });

    return {burger};
}

function initializeUserMenu() {
    const userMenu = document.getElementById('userMenu');
    const userButton = document.getElementById('userBtn');

    if (!userMenu || !userButton) {
        return;
    }

    // One path for every open and close, so the class the CSS reads and the
    // aria-expanded the button reports can never drift apart.
    function setOpen(open) {
        userMenu.classList.toggle('open', open);
        userButton.setAttribute('aria-expanded', String(open));
    }

    userButton.addEventListener('click', () => {
        setOpen(!userMenu.classList.contains('open'));
    });

    document.addEventListener('click', event => {
        if (!userMenu.contains(event.target)) {
            setOpen(false);
        }
    });

    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || !userMenu.classList.contains('open')) {
            return;
        }

        // Closing hides the menu, so focus inside it has to be moved somewhere
        // deliberate rather than being dropped back to the document.
        const closingFocusedMenu = userMenu.contains(document.activeElement);
        setOpen(false);

        if (closingFocusedMenu) {
            userButton.focus();
        }
    });
}

function initializeTooltips(burger) {
    const HIDE_DELAY_MS = 150;
    const tooltip = document.createElement('div');
    tooltip.id = 'admin-nav-tooltip';
    tooltip.className = 'tip';
    tooltip.setAttribute('role', 'tooltip');
    document.body.appendChild(tooltip);

    let tooltipTarget = null;
    let hideTimer = null;

    function cancelHide() {
        if (hideTimer !== null) {
            clearTimeout(hideTimer);
            hideTimer = null;
        }
    }

    function clearDescribedBy(target) {
        if (!target) {
            return;
        }

        const ids = (target.getAttribute('aria-describedby') || '')
            .split(/\s+/)
            .filter(id => id && id !== tooltip.id);

        if (ids.length > 0) {
            target.setAttribute('aria-describedby', ids.join(' '));
        } else {
            target.removeAttribute('aria-describedby');
        }
    }

    function setDescribedBy(target) {
        const ids = (target.getAttribute('aria-describedby') || '')
            .split(/\s+/)
            .filter(Boolean);

        if (!ids.includes(tooltip.id)) {
            ids.push(tooltip.id);
        }

        target.setAttribute('aria-describedby', ids.join(' '));
    }

    function hideTooltip() {
        cancelHide();
        clearDescribedBy(tooltipTarget);
        tooltip.classList.remove('show');
        tooltipTarget = null;
    }

    function scheduleHide() {
        cancelHide();
        hideTimer = window.setTimeout(() => {
            hideTimer = null;
            if (tooltipTarget && document.activeElement === tooltipTarget) {
                return;
            }
            hideTooltip();
        }, HIDE_DELAY_MS);
    }

    function showTooltip(target) {
        if (!document.body.classList.contains('collapsed') || window.innerWidth <= MOBILE_BREAKPOINT || !target.dataset.tip) {
            return;
        }

        cancelHide();

        if (tooltipTarget && tooltipTarget !== target) {
            clearDescribedBy(tooltipTarget);
        }

        tooltipTarget = target;
        tooltip.textContent = target.dataset.tip;
        setDescribedBy(target);

        const targetBounds = target.getBoundingClientRect();
        tooltip.style.top = `${targetBounds.top + targetBounds.height / 2 - tooltip.offsetHeight / 2}px`;
        tooltip.style.left = `${targetBounds.right + 8}px`;
        tooltip.classList.add('show');
    }

    document.querySelectorAll('[data-tip]').forEach(element => {
        element.addEventListener('mouseenter', () => showTooltip(element));
        element.addEventListener('mouseleave', scheduleHide);
        element.addEventListener('focus', () => showTooltip(element));
        element.addEventListener('blur', hideTooltip);
    });

    tooltip.addEventListener('mouseenter', cancelHide);
    tooltip.addEventListener('mouseleave', scheduleHide);

    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && tooltip.classList.contains('show')) {
            hideTooltip();
        }
    });

    if (burger) {
        burger.addEventListener('click', hideTooltip);
    }

    document.querySelector('.sidebar-scroll')?.addEventListener('scroll', hideTooltip);
    window.addEventListener('resize', hideTooltip);
}

function initializeScopeDeletionDialog() {
    document.querySelectorAll('[data-action="delete-scope"]').forEach(button => {
        button.addEventListener('click', () => {
            const dialog = document.getElementById('delete-scope-modal');
            if (!dialog) {
                return;
            }

            const scopeName = button.dataset.deleteName || '';
            const referenceCount = parseInt(button.dataset.referenceCount || '0', 10);
            const isReferenced = referenceCount > 0;

            dialog.querySelector('#delete-scope-modal-name-input').value = scopeName;
            dialog.querySelector('#delete-scope-modal-name-text').textContent = scopeName;
            dialog.querySelector('#delete-scope-modal-blocked-name-text').textContent = scopeName;
            dialog.querySelector('#delete-scope-modal-blocked-count').textContent = referenceCount;
            dialog.querySelector('#delete-scope-modal-message').hidden = isReferenced;
            dialog.querySelector('#delete-scope-modal-blocked-message').hidden = !isReferenced;
            dialog.setAttribute('aria-describedby', isReferenced ? 'delete-scope-modal-blocked-message' : 'delete-scope-modal-message');
            dialog.querySelector('#delete-scope-modal-confirm').disabled = isReferenced;

            dialog.showModal();
        });
    });
}

function initializeDialogCloseButtons() {
    document.querySelectorAll('[data-action="close-modal"]').forEach(button => {
        button.addEventListener('click', () => button.closest('dialog').close());
    });
}

function syncPresetSelection(cards, isSelected) {
    const predicate = typeof isSelected === 'function'
        ? isSelected
        : card => card === isSelected;

    cards.forEach(card => {
        const selected = Boolean(predicate(card));
        card.classList.toggle('active', selected);
        card.setAttribute('aria-pressed', String(selected));
    });
}

const liveRegionTimers = new WeakMap();

function announceStatus(message, politeness = 'polite') {
    if (!message) {
        return;
    }

    const id = politeness === 'assertive' ? 'live-status-assertive' : 'live-status-polite';
    const region = document.getElementById(id);
    if (!region) {
        return;
    }

    const existingTimer = liveRegionTimers.get(region);
    if (existingTimer) {
        clearTimeout(existingTimer);
    }

    region.textContent = '';
    const timerId = setTimeout(() => {
        region.textContent = message;
        liveRegionTimers.delete(region);
    }, 50);
    liveRegionTimers.set(region, timerId);
}

window.announceStatus = announceStatus;

function initializeCopyButtons() {
    document.querySelectorAll('[data-copy-target]').forEach(button => {
        button.addEventListener('click', () => {
            const target = document.getElementById(button.dataset.copyTarget);
            if (!target) {
                return;
            }

            if (typeof target.select === 'function') {
                target.select();
            }

            const textToCopy = target.value !== undefined ? target.value : (target.textContent || '');
            navigator.clipboard?.writeText(textToCopy).then(() => {
                const origText = button.dataset.origText || button.textContent;
                button.dataset.origText = origText;
                button.textContent = 'Copied!';
                announceStatus(button.dataset.copyAnnouncement || 'Secret copied to clipboard.', 'polite');
                clearTimeout(Number(button.dataset.copyTimerId));
                button.dataset.copyTimerId = String(setTimeout(() => {
                    button.textContent = origText;
                }, 2000));
            });
        });
    });
}

function initializeConfirmActions() {
    document.addEventListener('click', event => {
        const trigger = event.target?.closest?.('[data-confirm]');
        if (!trigger || trigger.disabled) {
            return;
        }

        if (!window.confirm(trigger.dataset.confirm)) {
            event.preventDefault();
        }
    });
}

