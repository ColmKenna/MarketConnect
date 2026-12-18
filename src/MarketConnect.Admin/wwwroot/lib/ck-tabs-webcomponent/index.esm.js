// Locally patched vendored copy of @colmkenna/ck-tabs.
// Accessibility and responsive enhancements (mobile-breakpoint attribute,
// --tab-heading-padding / --tab-panel-padding CSS custom properties, ::part hooks,
// and conditional tabpanel focusability without unconditional tabindex="0" on
// .panel-content) are maintained here and protected from being overwritten by
// scripts/copy-ck-tabs.js until released upstream.
const DEFAULT_MOBILE_BREAKPOINT = '600px';
const VALID_BREAKPOINT_RE = /^\d+(?:\.\d+)?(?:px|rem|em|vw|ch)$/i;
const FOCUSABLE_SELECTOR = [
    'a[href]',
    'area[href]',
    'button:not([disabled])',
    'input:not([disabled]):not([type="hidden"])',
    'select:not([disabled])',
    'textarea:not([disabled])',
    'details',
    'summary',
    'iframe',
    'audio[controls]',
    'video[controls]',
    '[contenteditable]:not([contenteditable="false"])',
    '[tabindex]:not([tabindex="-1"])',
].join(', ');

/**
 * Individual tab element that holds tab content and label
 */
class CKTab extends HTMLElement {
    constructor() {
        super();
    }
    connectedCallback() {
        // Tab content is handled by the parent ck-tabs component
    }
    /**
     * Gets the label text for this tab
     */
    get label() {
        return this.getAttribute('label') || 'Tab';
    }
    /**
     * Sets the label text for this tab
     */
    set label(value) {
        this.setAttribute('label', value);
    }
    /**
     * Gets whether this tab is currently active
     */
    get active() {
        return this.hasAttribute('active');
    }
    /**
     * Sets whether this tab is currently active
     */
    set active(value) {
        if (value) {
            this.setAttribute('active', '');
        }
        else {
            this.removeAttribute('active');
        }
    }
}
/**
 * Container element that manages tab state and presentation
 */
class CKTabs extends HTMLElement {
    static get observedAttributes() {
        return ['aria-label', 'mobile-breakpoint'];
    }
    constructor() {
        super();
        this.currentActiveIndex = 0;
        this.shadow = this.attachShadow({ mode: 'open' });
    }
    connectedCallback() {
        this.render();
        this.setupEventListeners();
    }
    attributeChangedCallback(name, oldValue, newValue) {
        if (oldValue === newValue) {
            return;
        }
        if (name === 'aria-label') {
            this.syncTablistLabel();
        }
        else if (name === 'mobile-breakpoint' && this.shadow?.querySelector('.tab-headings')) {
            this.updateStyles();
        }
    }
    getMobileBreakpoint() {
        const raw = (this.getAttribute('mobile-breakpoint') || '').trim();
        return VALID_BREAKPOINT_RE.test(raw) ? raw : DEFAULT_MOBILE_BREAKPOINT;
    }
    hasFocusableContent(tab) {
        return Boolean(tab && tab.querySelector(FOCUSABLE_SELECTOR));
    }
    syncTablistLabel(tabHeadings = this.shadow?.querySelector('.tab-headings')) {
        if (!tabHeadings) {
            return;
        }
        const ariaLabel = this.getAttribute('aria-label');
        if (ariaLabel && ariaLabel.trim() !== '') {
            tabHeadings.setAttribute('aria-label', ariaLabel);
        }
        else {
            tabHeadings.removeAttribute('aria-label');
        }
    }
    /**
     * Builds the shadow DOM CSS text using the configured mobile-breakpoint and CSS custom properties
     */
    buildCssText() {
        const breakpoint = this.getMobileBreakpoint();
        return `
      .tab-headings {
        display: flex;
        flex-direction: row;
        flex-wrap: wrap;
        width: 100%;
        border-bottom: 1px solid var(--tab-border, #e0e0e0);
        background: var(--tab-bg, #ffffff);
      }
      :host {
        display: flex;
        flex-wrap: wrap;
        background: var(--tab-bg, #ffffff);
        border: 1px solid var(--tab-border, #e0e0e0);
        border-radius: 8px;
        align-items: stretch;
        width: 100%;
        max-width: 100%;
        margin: 0 auto;
        overflow: visible;
        box-sizing: border-box;
        font-family: var(--tab-font-family, -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif);
      }

      .tab-heading {
        width: auto;
        padding: var(--tab-heading-padding, 20px 30px);
        background: var(--tab-bg, #ffffff);
        cursor: pointer;
        font-weight: bold;
        font-size: 18px;
        color: var(--tab-text, #333333);
        transition: background 0.1s, color 0.1s;
        border: none;
        border-bottom: none;
        border-radius: 8px 8px 0 0;
        text-align: left;
        font-family: inherit;
        box-sizing: border-box;
      }

      .tab-heading:hover {
        background: var(--tab-hover-bg, #f5f5f5);
      }

      .tab-heading:active {
        background: var(--primary-color, #007bff);
        color: var(--text-light, #ffffff);
      }

      .tab-heading:focus {
        outline: 2px solid var(--focus-color, #007bff);
        outline-offset: -2px;
      }

      .tab-heading.active {
        background: var(--primary-hover, #0056b3);
        color: var(--text-light, #ffffff);
        border-bottom: 3px solid var(--primary-color, #007bff);
      }

      .panel {
        display: none;
        background: var(--tab-content-bg, #ffffff);
        width: 100%;
        order: 99;
        border-bottom-left-radius: 8px;
        border-bottom-right-radius: 8px;
        height: var(--tab-panel-height, auto);
        max-height: var(--tab-panel-max-height, none);
        overflow: var(--tab-panel-overflow, visible);
        box-sizing: border-box;
      }

      .panel.active {
        display: block;
      }

      .panel:focus-visible {
        outline: 2px solid var(--focus-color, #007bff);
        outline-offset: -2px;
      }

      .panel-content {
        width: 100%;
        height: var(--tab-panel-content-height, 100%);
        max-height: var(--tab-panel-content-max-height, none);
        padding: var(--tab-panel-padding, 20px 30px 30px);
        overflow-x: var(--tab-panel-overflow-x, visible);
        overflow-y: var(--tab-panel-overflow-y, visible);
        color: var(--tab-content-text, #333333);
        box-sizing: border-box;
      }

      .panel-content:focus-visible {
        outline: 2px solid var(--focus-color, #007bff);
        outline-offset: -2px;
      }

      .panel-content h1 {
        margin: 0;
        font-family: var(--heading-font-family, serif);
        font-size: 36px;
        color: var(--tab-content-text, #333333);
      }

      .panel-content p,
      .panel-content ul {
        margin-top: 20px;
        margin-bottom: 0;
        padding: 0;
        font-size: 20px;
        line-height: 1.5;
        color: var(--tab-content-text, #333333);
      }

      .panel-content ul {
        padding-left: 20px;
      }

      .panel-content li {
        margin-bottom: 10px;
      }

      /* Custom scrollbar for panel content */
      .panel-content::-webkit-scrollbar {
        width: 8px;
      }

      .panel-content::-webkit-scrollbar-track {
        background: var(--scrollbar-track, #f1f1f1);
        border-radius: 4px;
      }

      .panel-content::-webkit-scrollbar-thumb {
        background: var(--scrollbar-thumb, #c1c1c1);
        border-radius: 4px;
      }

      .panel-content::-webkit-scrollbar-thumb:hover {
        background: var(--primary-hover, #0056b3);
      }

      /* Responsive design for mobile (matches <= mobile-breakpoint) */
      @media (max-width: ${breakpoint}) {
        .tab-heading {
          width: 100%;
          border-bottom: 1px solid var(--tab-border, #e0e0e0);
          border-radius: 0;
        }

        .tab-heading.active {
          border-bottom: 3px solid var(--primary-color, #007bff);
        }

        .panel {
          order: 0;
          border-bottom-left-radius: 0;
          border-bottom-right-radius: 0;
        }
      }

      /* High contrast mode support */
      @media (prefers-contrast: high) {
        :host {
          border: 2px solid;
        }
        
        .tab-heading {
          border: 1px solid;
        }
      }

      /* Reduced motion support */
      @media (prefers-reduced-motion: reduce) {
        .tab-heading {
          transition: none;
        }
      }
    `;
    }
    /**
     * Updates already-applied styles when mobile-breakpoint changes dynamically
     */
    updateStyles() {
        const cssText = this.buildCssText();
        if (this.styleSheet && 'replaceSync' in CSSStyleSheet.prototype) {
            this.styleSheet.replaceSync(cssText);
            return;
        }
        const styleEl = this.shadow?.querySelector('style');
        if (styleEl) {
            styleEl.textContent = cssText;
        }
    }
    /**
     * Creates and applies styles using Constructable Stylesheet Pattern with fallback
     */
    createStyles() {
        const cssText = this.buildCssText();
        // Try to use Constructable Stylesheet Pattern for modern browsers
        if ('replaceSync' in CSSStyleSheet.prototype) {
            try {
                if (!this.styleSheet) {
                    this.styleSheet = new CSSStyleSheet();
                }
                this.styleSheet.replaceSync(cssText);
                this.shadow.adoptedStyleSheets = [this.styleSheet];
                return '';
            }
            catch (error) {
                console.warn('Constructable Stylesheets not supported, falling back to style element');
            }
        }
        // Fallback for Safari and older browsers
        return `<style>${cssText}</style>`;
    }
    /**
     * Renders the tab component with all tabs and panels
     */
    render() {
        const tabs = Array.from(this.querySelectorAll('ck-tab'));
        let activeIndex = tabs.findIndex((tab) => tab.active);
        if (activeIndex === -1)
            activeIndex = 0;
        this.currentActiveIndex = activeIndex;
        // Update the active state on all tab elements
        tabs.forEach((tab, index) => {
            tab.active = index === activeIndex;
        });
        const styleElement = this.createStyles();
        const headingsHtml = tabs
            .map((tab, index) => `
      <button 
        class="tab-heading ${index === activeIndex ? 'active' : ''}" 
        part="${index === activeIndex ? 'tab-heading tab-heading-active' : 'tab-heading'}"
        data-index="${index}"
        role="tab"
        aria-selected="${index === activeIndex}"
        aria-controls="panel-${index}"
        id="tab-${index}"
        tabindex="${index === activeIndex ? '0' : '-1'}"
        type="button"
      >
        ${this.escapeHtml(tab.label)}
      </button>
      `)
            .join('');
        const panelsHtml = tabs
            .map((tab, index) => {
            const panelTabIndex = this.hasFocusableContent(tab) ? '' : 'tabindex="0"';
            return `
      <div 
        class="panel ${index === activeIndex ? 'active' : ''}"
        part="panel"
        role="tabpanel"
        aria-labelledby="tab-${index}"
        id="panel-${index}"
        ${panelTabIndex}
        ${index !== activeIndex ? 'aria-hidden="true"' : ''}
      >
        <div class="panel-content" part="panel-content">
        <slot name="tab-${index}"></slot>
        </div>
      </div>
      `;
        })
            .join('');
        this.shadow.innerHTML = `
      ${styleElement}
      <div class="tab-headings" part="tab-headings" role="tablist">${headingsHtml}</div>
      ${panelsHtml}
    `;
        this.syncTablistLabel();
        // Assign slot names to tabs
        tabs.forEach((tab, index) => {
            tab.setAttribute('slot', `tab-${index}`);
        });
    }
    /**
     * Sets up event listeners for tab interaction
     */
    setupEventListeners() {
        this.shadow.addEventListener('click', (e) => {
            const target = e.target;
            if (target.classList.contains('tab-heading')) {
                const index = parseInt(target.dataset.index || '0');
                this.setActiveTab(index);
            }
        });
        // Keyboard navigation support
        this.shadow.addEventListener('keydown', (e) => {
            const keyEvent = e;
            const target = keyEvent.target;
            if (target.classList.contains('tab-heading')) {
                const index = parseInt(target.dataset.index || '0');
                const tabs = this.shadow.querySelectorAll('.tab-heading');
                switch (keyEvent.key) {
                    case 'ArrowLeft':
                    case 'ArrowUp': {
                        keyEvent.preventDefault();
                        const prevIndex = index > 0 ? index - 1 : tabs.length - 1;
                        this.setActiveTab(prevIndex);
                        tabs[prevIndex].focus();
                        break;
                    }
                    case 'ArrowRight':
                    case 'ArrowDown': {
                        keyEvent.preventDefault();
                        const nextIndex = index < tabs.length - 1 ? index + 1 : 0;
                        this.setActiveTab(nextIndex);
                        tabs[nextIndex].focus();
                        break;
                    }
                    case 'Home': {
                        keyEvent.preventDefault();
                        this.setActiveTab(0);
                        tabs[0].focus();
                        break;
                    }
                    case 'End': {
                        keyEvent.preventDefault();
                        this.setActiveTab(tabs.length - 1);
                        tabs[tabs.length - 1].focus();
                        break;
                    }
                }
            }
        });
    }
    /**
     * Sets the active tab by index
     */
    setActiveTab(index) {
        const tabs = this.querySelectorAll('ck-tab');
        const headings = this.shadow.querySelectorAll('.tab-heading');
        const panels = this.shadow.querySelectorAll('.panel');
        const previousActiveIndex = this.currentActiveIndex;
        // Remove active state from all elements
        headings.forEach((h) => {
            h.classList.remove('active');
            h.setAttribute('part', 'tab-heading');
            h.setAttribute('aria-selected', 'false');
            h.setAttribute('tabindex', '-1');
        });
        panels.forEach((p) => {
            p.classList.remove('active');
            p.setAttribute('aria-hidden', 'true');
        });
        tabs.forEach((t) => t.removeAttribute('active'));
        // Set active state for selected elements
        if (headings[index]) {
            headings[index].classList.add('active');
            headings[index].setAttribute('part', 'tab-heading tab-heading-active');
            headings[index].setAttribute('aria-selected', 'true');
            headings[index].setAttribute('tabindex', '0');
        }
        if (panels[index]) {
            panels[index].classList.add('active');
            panels[index].removeAttribute('aria-hidden');
        }
        if (tabs[index]) {
            tabs[index].setAttribute('active', '');
        }
        this.currentActiveIndex = index;
        // Dispatch custom events
        this.dispatchEvent(new CustomEvent('tab-change', {
            detail: {
                activeIndex: index,
                activeTab: tabs[index],
                previousActiveIndex,
                previousActiveTab: tabs[previousActiveIndex],
            },
            bubbles: true,
        }));
        this.dispatchEvent(new CustomEvent('tab-selected', {
            detail: {
                selectedIndex: index,
                selectedTab: tabs[index],
                tabLabel: tabs[index] ? tabs[index].label : '',
                tabElement: this,
                timestamp: Date.now(),
            },
            bubbles: true,
        }));
    }
    /**
     * Escapes HTML to prevent XSS
     */
    escapeHtml(text) {
        const div = document.createElement('div');
        div.textContent = text;
        return div.innerHTML;
    }
    // Public API methods
    /**
     * Gets the currently active tab element
     */
    getActiveTab() {
        const tabs = this.querySelectorAll('ck-tab');
        return tabs[this.currentActiveIndex];
    }
    /**
     * Gets the index of the currently active tab
     */
    getActiveIndex() {
        return this.currentActiveIndex;
    }
    /**
     * Activates a tab by index
     */
    activateTab(index) {
        const tabs = this.querySelectorAll('ck-tab');
        if (index >= 0 && index < tabs.length) {
            this.setActiveTab(index);
        }
    }
    /**
     * Adds a new tab programmatically
     */
    addTab(label, content, active = false) {
        const tab = document.createElement('ck-tab');
        tab.label = label;
        tab.innerHTML = content;
        if (active) {
            // Deactivate all existing tabs first
            const existingTabs = Array.from(this.querySelectorAll('ck-tab'));
            existingTabs.forEach((existingTab) => {
                existingTab.active = false;
            });
            tab.active = true;
        }
        this.appendChild(tab);
        this.render();
        return tab;
    }
    /**
     * Removes a tab by index
     */
    removeTab(index) {
        const tabs = this.querySelectorAll('ck-tab');
        if (index >= 0 && index < tabs.length) {
            tabs[index].remove();
            // If we removed the active tab, activate the first available tab
            if (index === this.currentActiveIndex && tabs.length > 1) {
                this.currentActiveIndex = Math.min(index, tabs.length - 2);
            }
            this.render();
            return true;
        }
        return false;
    }
}
// Register the custom elements
if (!customElements.get('ck-tab')) {
    customElements.define('ck-tab', CKTab);
}
if (!customElements.get('ck-tabs')) {
    customElements.define('ck-tabs', CKTabs);
}

export { CKTab, CKTabs };
//# sourceMappingURL=index.esm.js.map
