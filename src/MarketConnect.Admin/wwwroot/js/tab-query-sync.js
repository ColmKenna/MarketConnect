function wireQueryStringTabs(tabsElement, defaultTab) {
    if (!tabsElement || !window.customElements) {
        return;
    }

    const normalizedDefaultTab = (defaultTab || '').trim().toLowerCase();
    let isSyncingFromQuery = false;

    const resolveTabMatch = (tabs, rawRequestedTab) => {
        const requestedTab = (rawRequestedTab || '').trim().toLowerCase() || normalizedDefaultTab;
        let tabIndex = tabs.findIndex(tab => (tab.dataset.tab || '').trim().toLowerCase() === requestedTab);

        if (tabIndex < 0 && normalizedDefaultTab) {
            tabIndex = tabs.findIndex(tab => (tab.dataset.tab || '').trim().toLowerCase() === normalizedDefaultTab);
        }

        if (tabIndex < 0) {
            tabIndex = 0;
        }

        const canonicalTab = (tabs[tabIndex]?.dataset.tab || normalizedDefaultTab || '').trim().toLowerCase();
        return {tabIndex, canonicalTab};
    };

    const syncTabFromQuery = ({normalizeUrl = false} = {}) => {
        const tabs = Array.from(tabsElement.querySelectorAll('ck-tab'));
        if (tabs.length === 0) {
            return;
        }

        const url = new URL(window.location.href);
        const hasTabParam = url.searchParams.has('tab');
        const rawTabParam = url.searchParams.get('tab');
        const {tabIndex, canonicalTab} = resolveTabMatch(tabs, rawTabParam);

        if (normalizeUrl && hasTabParam && canonicalTab && rawTabParam !== canonicalTab) {
            url.searchParams.set('tab', canonicalTab);
            window.history.replaceState(window.history.state, '', url);
        }

        if (typeof tabsElement.activateTab === 'function') {
            isSyncingFromQuery = true;
            try {
                tabsElement.activateTab(tabIndex);
            } finally {
                isSyncingFromQuery = false;
            }
        }
    };

    customElements.whenDefined('ck-tabs').then(() => {
        syncTabFromQuery({normalizeUrl: true});

        tabsElement.addEventListener('tab-selected', event => {
            if (isSyncingFromQuery) {
                return;
            }

            const selectedTabName = (event.detail.selectedTab?.dataset.tab || '').trim().toLowerCase();
            if (!selectedTabName) {
                return;
            }

            const url = new URL(window.location.href);
            if (url.searchParams.get('tab') === selectedTabName) {
                return;
            }

            url.searchParams.set('tab', selectedTabName);
            window.history.pushState(null, '', url);
        });

        window.addEventListener('popstate', () => syncTabFromQuery({normalizeUrl: true}));
    });
}
