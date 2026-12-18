import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import test from 'node:test';
import vm from 'node:vm';

const scriptUrl = new URL('../wwwroot/js/verification-review.js', import.meta.url);
const scriptSource = await readFile(scriptUrl, 'utf8');

class FakeClock {
    constructor(startMs = 1_700_000_000_000) {
        this.nowMs = startMs;
        this.nextId = 1;
        this.timers = new Map();
    }

    now() {
        return this.nowMs;
    }

    setTimeout(fn, delay = 0) {
        const id = this.nextId++;
        this.timers.set(id, {fn, runAt: this.nowMs + Math.max(0, delay), interval: null});
        return id;
    }

    clearTimeout(id) {
        this.timers.delete(id);
    }

    setInterval(fn, delay = 0) {
        const id = this.nextId++;
        const step = Math.max(1, delay);
        this.timers.set(id, {fn, runAt: this.nowMs + step, interval: step});
        return id;
    }

    clearInterval(id) {
        this.timers.delete(id);
    }

    async flushMicrotasks() {
        for (let i = 0; i < 8; i++) {
            await Promise.resolve();
        }
    }

    async advance(ms) {
        const target = this.nowMs + ms;
        while (true) {
            let nextEntry = null;
            for (const [id, timer] of this.timers.entries()) {
                if (timer.runAt <= target && (!nextEntry || timer.runAt < nextEntry.timer.runAt)) {
                    nextEntry = {id, timer};
                }
            }
            if (!nextEntry) break;
            this.nowMs = nextEntry.timer.runAt;
            if (nextEntry.timer.interval !== null) {
                nextEntry.timer.runAt = this.nowMs + nextEntry.timer.interval;
            } else {
                this.timers.delete(nextEntry.id);
            }
            nextEntry.timer.fn();
            await this.flushMicrotasks();
        }
        this.nowMs = target;
        await this.flushMicrotasks();
    }
}

class FakeFormData {
    constructor(form) {
        this.entries = new Map(form ? form._fields : []);
    }

    set(key, value) {
        this.entries.set(key, String(value));
    }

    get(key) {
        return this.entries.get(key) ?? null;
    }

    has(key) {
        return this.entries.has(key);
    }

    delete(key) {
        this.entries.delete(key);
    }
}

function createHarness({hidden = false, pageCount = 0, fetchImpl} = {}) {
    const clock = new FakeClock();
    const windowListeners = new Map();
    const documentListeners = new Map();
    const beacons = [];
    const pulseRequests = [];
    const appendedPages = [];
    const buttons = [{disabled: true}, {disabled: true}];
    const alertAttributes = new Map();
    const alertEl = {
        textContent: '',
        hidden: true,
        setAttribute(name, value) {
            alertAttributes.set(name, String(value));
        },
        getAttribute(name) {
            return alertAttributes.get(name) ?? null;
        },
        removeAttribute(name) {
            alertAttributes.delete(name);
        }
    };

    const form = {
        action: '/Verification?handler=Finish',
        confirmed: {checked: false},
        reason: {value: ''},
        note: {value: ''},
        _fields: [
            ['id', 'case-1'],
            ['token', 'token-1'],
            ['note', 'draft'],
            ['reason', 'Other'],
            ['confirmed', 'true']
        ],
        onsubmit: null,
        querySelector(selector) {
            if (selector === '#decision-error') return alertEl;
            return null;
        },
        querySelectorAll(selector) {
            if (selector === 'button') return buttons;
            return [];
        }
    };

    const viewer = {
        dataset: {pageCount: String(pageCount)},
        children: ['initial'],
        replaceChildren(...items) {
            this.children = items;
        }
    };

    const liveRegion = {textContent: ''};
    const focused = [];

    const pagesEl = {
        append(node) {
            appendedPages.push(node);
        }
    };

    const document = {
        hidden,
        querySelector(selector) {
            if (selector === '#decision') return form;
            if (selector === '#viewer') return viewer;
            if (selector === '#pages') return pagesEl;
            return null;
        },
        getElementById(id) {
            return id === 'live-status-assertive' ? liveRegion : null;
        },
        createElement(tag) {
            return {
                tagName: tag.toUpperCase(),
                tabIndex: 0,
                textContent: '',
                focus() {
                    focused.push(this);
                }
            };
        },
        addEventListener(type, fn) {
            if (!documentListeners.has(type)) documentListeners.set(type, []);
            documentListeners.get(type).push(fn);
        }
    };

    const defaultFetch = async (url, options) => {
        if (url === '/Verification?handler=Pulse') {
            pulseRequests.push({
                at: clock.now(),
                active: options.body.get('active'),
                hasNote: options.body.has('note'),
                hasReason: options.body.has('reason'),
                hasConfirmed: options.body.has('confirmed')
            });
            return {ok: true, status: 204};
        }
        return {
            ok: true,
            status: 200,
            async blob() {
                return {};
            }
        };
    };

    const sandbox = {
        document,
        FormData: FakeFormData,
        Date: {now: () => clock.now()},
        setTimeout: (fn, ms) => clock.setTimeout(fn, ms),
        clearTimeout: id => clock.clearTimeout(id),
        setInterval: (fn, ms) => clock.setInterval(fn, ms),
        clearInterval: id => clock.clearInterval(id),
        AbortSignal: {timeout: ms => ({timeoutMs: ms})},
        URL: {
            createObjectURL: () => 'blob:mock',
            revokeObjectURL: () => {}
        },
        Image: class {
            constructor() {
                this.style = {};
            }

            async decode() {}
        },
        navigator: {
            sendBeacon(url, data) {
                beacons.push({url, data});
                return true;
            }
        },
        addEventListener(type, fn) {
            if (!windowListeners.has(type)) windowListeners.set(type, []);
            windowListeners.get(type).push(fn);
        },
        fetch: fetchImpl ? (url, options) => fetchImpl(url, options, clock) : defaultFetch
    };

    vm.runInNewContext(scriptSource, sandbox);

    return {
        clock,
        document,
        form,
        viewer,
        liveRegion,
        focused,
        buttons,
        alertEl,
        beacons,
        pulseRequests,
        appendedPages,
        dispatchWindow(type) {
            for (const fn of windowListeners.get(type) ?? []) fn();
        },
        setHidden(value) {
            document.hidden = value;
            for (const fn of documentListeners.get('visibilitychange') ?? []) fn();
        }
    };
}

test('visible active tab polls every 30s and throttles Renew to at most once every 5 minutes', async () => {
    const h = createHarness();

    // Simulate continuous reviewer activity over 60 minutes (every 15 seconds).
    for (let i = 0; i < 240; i++) {
        h.dispatchWindow('pointerdown');
        await h.clock.advance(15_000);
    }

    const totalPolls = h.pulseRequests.length;
    const renewPolls = h.pulseRequests.filter(r => r.active === 'true');
    const checkPolls = h.pulseRequests.filter(r => r.active === 'false');

    assert.equal(totalPolls, 120, 'expected 2 polls/min over 60 minutes');
    assert.equal(renewPolls.length, 12, 'expected at most 12 Renew requests per hour');
    assert.equal(checkPolls.length, 108);

    // Verify every renewal is at least 5 minutes apart and keeps a 15-minute lease alive.
    let leaseUntil = 1_700_000_000_000 + 15 * 60_000;
    let prevRenewAt = 1_700_000_000_000;
    for (const req of h.pulseRequests) {
        assert.ok(req.at < leaseUntil, `lease expired before poll at ${req.at}`);
        if (req.active === 'true') {
            assert.ok(req.at - prevRenewAt >= 5 * 60_000, 'renewed sooner than 5 minutes');
            prevRenewAt = req.at;
            leaseUntil = req.at + 15 * 60_000;
        }
    }
});

test('visible idle tab never sends active=true Renew requests', async () => {
    const h = createHarness();

    await h.clock.advance(15 * 60_000);

    assert.equal(h.pulseRequests.length, 30);
    assert.equal(h.pulseRequests.filter(r => r.active === 'true').length, 0);
});

test('hidden tab sends zero Pulse requests and triggers one immediate check on becoming visible', async () => {
    const h = createHarness();

    // Hide the tab after 10 seconds and stay hidden for 10 minutes.
    await h.clock.advance(10_000);
    h.setHidden(true);
    h.dispatchWindow('keydown'); // Ignored while hidden.
    await h.clock.advance(10 * 60_000);

    assert.equal(h.pulseRequests.length, 0, 'hidden tab must not send any Pulse requests');

    // Return to the tab: should immediately send one Check (not Renew, since interaction was while hidden).
    h.setHidden(false);
    await h.clock.flushMicrotasks();

    assert.equal(h.pulseRequests.length, 1);
    assert.equal(h.pulseRequests[0].active, 'false');

    // Next scheduled poll occurs 30 seconds after the visibility-return check settles.
    await h.clock.advance(29_999);
    assert.equal(h.pulseRequests.length, 1);
    await h.clock.advance(1);
    assert.equal(h.pulseRequests.length, 2);
});

test('7-second server latency never causes overlapping Pulse requests and waits until settlement', async () => {
    let currentInFlight = 0;
    let maxInFlight = 0;
    const startedAt = [];

    const h = createHarness({
        fetchImpl: (url, _options, clock) => {
            if (url !== '/Verification?handler=Pulse') {
                return Promise.resolve({ok: true, status: 200, async blob() { return {}; }});
            }
            currentInFlight++;
            maxInFlight = Math.max(maxInFlight, currentInFlight);
            startedAt.push(clock.now());
            return new Promise(resolve => {
                clock.setTimeout(() => {
                    currentInFlight--;
                    resolve({ok: true, status: 204});
                }, 7_000);
            });
        }
    });

    const start = h.clock.now();
    await h.clock.advance(120_000);

    assert.equal(maxInFlight, 1, 'must never have more than one Pulse request in flight');
    assert.deepEqual(
        startedAt.map(t => t - start),
        [30_000, 67_000, 104_000],
        'next 30s timer must start only after the 7s request settles'
    );
});

test('returning to visible while a Pulse is in flight queues one follow-up check without overlapping', async () => {
    let currentInFlight = 0;
    let maxInFlight = 0;
    let requestCount = 0;
    let resolveFirst;

    const h = createHarness({
        fetchImpl: url => {
            if (url !== '/Verification?handler=Pulse') {
                return Promise.resolve({ok: true, status: 200, async blob() { return {}; }});
            }
            requestCount++;
            currentInFlight++;
            maxInFlight = Math.max(maxInFlight, currentInFlight);
            if (requestCount === 1) {
                return new Promise(resolve => {
                    resolveFirst = () => {
                        currentInFlight--;
                        resolve({ok: true, status: 204});
                    };
                });
            }
            currentInFlight--;
            return Promise.resolve({ok: true, status: 204});
        }
    });

    await h.clock.advance(30_000);
    assert.equal(requestCount, 1);

    // Tab hides and returns before the first request completes.
    h.setHidden(true);
    h.setHidden(false);
    await h.clock.flushMicrotasks();
    assert.equal(requestCount, 1, 'must not overlap while first request is still in flight');
    assert.equal(maxInFlight, 1);

    // First request settles -> queued visibility check runs immediately.
    resolveFirst();
    await h.clock.flushMicrotasks();
    assert.equal(requestCount, 2);
    assert.equal(maxInFlight, 1);
});

function assertReviewClosed(h) {
    assert.equal(h.viewer.children.length, 1);
    const [heading] = h.viewer.children;
    assert.equal(heading.tagName, 'H1');
    assert.equal(heading.textContent, 'Review closed.');
    assert.equal(heading.tabIndex, -1);
    assert.deepEqual(h.focused, [heading]);
    assert.equal(h.viewer.dataset.closed, 'true');
}

test('HTTP 403 clears viewer to Review closed. and halts further polling', async () => {
    let calls = 0;
    const h = createHarness({
        fetchImpl: async url => {
            if (url === '/Verification?handler=Pulse') {
                calls++;
                return {ok: false, status: 403};
            }
            return {ok: true, status: 200, async blob() { return {}; }};
        }
    });

    await h.clock.advance(30_000);
    assert.equal(calls, 1);
    assertReviewClosed(h);

    // The closed message is announced through the assertive live region after the clear-then-set delay.
    assert.equal(h.liveRegion.textContent, '');
    await h.clock.advance(60);
    assert.equal(h.liveRegion.textContent, 'Review closed.');

    // Subsequent time and visibility changes must not send any more requests.
    await h.clock.advance(120_000);
    h.setHidden(true);
    h.setHidden(false);
    await h.clock.flushMicrotasks();
    assert.equal(calls, 1);
});

test('pagehide sends Exit beacon without decision fields and clears viewer', async () => {
    const h = createHarness();

    h.dispatchWindow('pagehide');

    assert.equal(h.beacons.length, 1);
    assert.equal(h.beacons[0].url, '/Verification?handler=Finish');
    assert.equal(h.beacons[0].data.get('action'), 'Exit');
    assert.equal(h.beacons[0].data.get('id'), 'case-1');
    assert.equal(h.beacons[0].data.get('token'), 'token-1');
    assert.equal(h.beacons[0].data.has('note'), false);
    assert.equal(h.beacons[0].data.has('reason'), false);
    assert.equal(h.beacons[0].data.has('confirmed'), false);
    assertReviewClosed(h);

    // No further polling after pagehide.
    await h.clock.advance(60_000);
    assert.equal(h.pulseRequests.length, 0);
});

test('decision submit applies role=alert and unhides #decision-error only when validation fails', () => {
    const h = createHarness();
    let prevented = false;

    assert.equal(h.alertEl.hidden, true);
    assert.equal(h.alertEl.getAttribute('role'), null);

    h.form.onsubmit({
        submitter: {value: 'Approve'},
        preventDefault() {
            prevented = true;
        }
    });

    assert.equal(prevented, true);
    assert.equal(h.alertEl.hidden, false);
    assert.equal(h.alertEl.getAttribute('role'), 'alert');
    assert.equal(
        h.alertEl.textContent,
        'Confirm checks to approve or choose a reason and explain Other to reject.'
    );

    prevented = false;
    h.form.confirmed.checked = true;
    h.form.onsubmit({
        submitter: {value: 'Approve'},
        preventDefault() {
            prevented = true;
        }
    });

    assert.equal(prevented, false);
    assert.equal(h.alertEl.hidden, true);
    assert.equal(h.alertEl.getAttribute('role'), null);
    assert.equal(h.alertEl.textContent, '');
});
