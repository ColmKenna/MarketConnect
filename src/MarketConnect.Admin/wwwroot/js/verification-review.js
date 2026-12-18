(() => {
    const form = document.querySelector('#decision');
    const viewer = document.querySelector('#viewer');
    if (!form || !viewer) return;

    const POLL_INTERVAL_MS = 30_000;
    const RENEW_INTERVAL_MS = 5 * 60_000;
    const REQUEST_TIMEOUT_MS = 10_000;

    const CLOSED_MESSAGE = 'Review closed.';

    const announceClosed = () => {
        if (typeof globalThis.announceStatus === 'function') {
            globalThis.announceStatus(CLOSED_MESSAGE, 'assertive');
            return;
        }
        // Fall back to the shared assertive live region when admin.js is not loaded on this page.
        const region = document.getElementById('live-status-assertive');
        if (!region) return;
        region.textContent = '';
        setTimeout(() => { region.textContent = CLOSED_MESSAGE; }, 50);
    };

    const proof = () => {
        const data = new FormData(form);
        for (const key of ['note', 'reason', 'confirmed']) data.delete(key);
        return data;
    };

    let active = false;
    let done = false;
    let inFlight = false;
    let timerId = null;
    let pendingVisibleCheck = false;
    let lastRenewedAt = Date.now();

    const cancelScheduled = () => {
        if (timerId !== null) {
            clearTimeout(timerId);
            timerId = null;
        }
    };

    const clear = () => {
        done = true;
        pendingVisibleCheck = false;
        cancelScheduled();

        const alreadyClosed = viewer.dataset.closed === 'true';
        viewer.dataset.closed = 'true';
        const heading = document.createElement('h1');
        heading.tabIndex = -1;
        heading.textContent = CLOSED_MESSAGE;
        viewer.replaceChildren(heading);
        if (!alreadyClosed) {
            heading.focus();
            announceClosed();
        }
    };

    for (const event of ['pointerdown', 'keydown', 'scroll']) {
        addEventListener(event, () => {
            if (!document.hidden) active = true;
        });
    }

    async function request(handler, key, value) {
        const data = proof();
        data.set(key, value);
        const response = await fetch('/Verification?handler=' + handler, {
            method: 'POST',
            body: data,
            redirect: 'error',
            signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS)
        });
        if (!response.ok) throw new Error();
        return response;
    }

    const scheduleNext = () => {
        cancelScheduled();
        if (done || document.hidden || inFlight) return;
        timerId = setTimeout(poll, POLL_INTERVAL_MS);
    };

    async function poll() {
        cancelScheduled();
        if (done || document.hidden || inFlight) return;

        const now = Date.now();
        const renew = active && !document.hidden && (now - lastRenewedAt >= RENEW_INTERVAL_MS);
        if (renew) active = false;

        inFlight = true;
        try {
            await request('Pulse', 'active', renew);
            if (done) return;
            if (renew) lastRenewedAt = Date.now();
        } catch {
            if (!done) clear();
            return;
        } finally {
            inFlight = false;
        }

        if (done || document.hidden) return;
        if (pendingVisibleCheck) {
            pendingVisibleCheck = false;
            void poll();
        } else {
            scheduleNext();
        }
    }

    document.addEventListener('visibilitychange', () => {
        if (done) return;
        if (document.hidden) {
            pendingVisibleCheck = false;
            cancelScheduled();
        } else if (inFlight) {
            pendingVisibleCheck = true;
        } else {
            void poll();
        }
    });

    if (!document.hidden) scheduleNext();

    const pageCount = Number(viewer.dataset.pageCount) || 0;
    (async () => {
        try {
            for (let i = 0; i < pageCount; i++) {
                const image = new Image();
                image.alt = 'Evidence page ' + (i + 1);
                image.style.width = '100%';
                image.src = URL.createObjectURL(await (await request('Image', 'position', i)).blob());
                try { await image.decode(); } finally { URL.revokeObjectURL(image.src); }
                if (done) return;
                document.querySelector('#pages').append(image);
            }
            form.querySelectorAll('button').forEach(button => button.disabled = false);
        } catch {
            clear();
        }
    })();

    form.onsubmit = event => {
        const action = event.submitter.value;
        const errorEl = form.querySelector('#decision-error');
        if ((action === 'Approve' && !form.confirmed.checked) ||
            (action === 'Reject' && (!form.reason.value || (form.reason.value === 'Other' && !form.note.value.trim())))) {
            event.preventDefault();
            if (errorEl) {
                errorEl.textContent = 'Confirm checks to approve or choose a reason and explain Other to reject.';
                errorEl.setAttribute('role', 'alert');
                errorEl.hidden = false;
            }
        } else {
            if (errorEl) {
                errorEl.textContent = '';
                errorEl.removeAttribute('role');
                errorEl.hidden = true;
            }
            done = true;
            cancelScheduled();
        }
    };

    addEventListener('pagehide', () => {
        if (!done) {
            const data = proof();
            data.set('action', 'Exit');
            navigator.sendBeacon(form.action, data);
        }
        clear();
    });
})();
