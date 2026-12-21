(() => {
    let listing = document.getElementById('catalog-listing');
    if (!listing) return;

    const announcement = document.getElementById('catalog-announcement');
    const error = document.getElementById('catalog-refresh-error');
    const sidebar = document.getElementById('catalog-sidebar');
    const searchHeading = document.getElementById('catalog-search-heading');
    const searchFields = searchHeading ? document.querySelectorAll('[data-live-search]') : [];
    const desktop = window.matchMedia('(min-width: 1024px)');
    let filters = listing.querySelector('#catalog-filters');
    let pending;
    let retry;
    let searchTimer;

    function placeFilters(open) {
        if (!filters) return;

        const target = desktop.matches ? sidebar : listing.querySelector('.catalog-body');
        target.prepend(filters);
        filters.open = open;
    }

    function inListing(target) {
        return listing.contains(target) || sidebar.contains(target);
    }

    listing.dataset.listingEnhanced = '';
    placeFilters(desktop.matches);
    desktop.addEventListener('change', () => {
        const active = document.activeElement;
        const restoreFocus = filters?.contains(active);
        placeFilters(desktop.matches || restoreFocus);
        if (restoreFocus) active.focus({ preventScroll: true });
    });

    function formUrl(form) {
        const url = new URL(form.action);
        for (const [name, value] of new FormData(form)) {
            if (value && !(name === 'sort' && value === 'relevance')) url.searchParams.append(name, value);
        }
        return url;
    }

    async function refresh(url, historyMethod) {
        clearTimeout(searchTimer);
        pending?.abort();
        const controller = new AbortController();
        pending = controller;
        retry = () => refresh(url, historyMethod);
        error.hidden = true;
        listing.setAttribute('aria-busy', 'true');
        announcement.textContent = 'Updating products…';

        try {
            const response = await fetch(url, {
                headers: { Accept: 'text/vnd.blendid.product-listing+html' },
                signal: controller.signal
            });
            if (!response.ok) throw new Error('Unable to load the listing.');
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const next = html.getElementById('catalog-listing');
            if (!next) throw new Error('The listing was missing from the response.');
            if (controller.signal.aborted) return;

            const active = document.activeElement;
            const restoreFocus = inListing(active) || error.contains(active);
            const openFilters = filters?.open ?? desktop.matches;
            const filterScrollTop = filters?.scrollTop ?? 0;
            next.dataset.listingEnhanced = '';

            filters?.remove();
            listing.replaceWith(next);
            listing = next;
            filters = listing.querySelector('#catalog-filters');
            placeFilters(openFilters);
            if (filters) filters.scrollTop = filterScrollTop;
            if (historyMethod && url.href !== window.location.href) history[historyMethod](null, '', url);

            if (searchHeading) {
                const term = url.searchParams.get('q') ?? '';
                searchHeading.textContent = term ? `Search results for “${term}”` : 'Search products';
                for (const input of searchFields) {
                    if (input.value.trim() !== term) input.value = term;
                }
            }

            const count = listing.querySelector('#catalog-result-count');
            if (restoreFocus) (document.getElementById(active.id) ?? count)?.focus({ preventScroll: true });
            announcement.textContent = count?.textContent ?? '';
        } catch {
            if (controller.signal.aborted) return;
            error.hidden = false;
            announcement.textContent = '';
        } finally {
            if (pending === controller) {
                listing.removeAttribute('aria-busy');
                pending = undefined;
            }
        }
    }

    for (const input of searchFields) {
        const search = (historyMethod = 'replaceState') => {
            const url = new URL(input.form.action);
            const term = input.value.trim();
            if (term) url.searchParams.set('q', term);
            refresh(url, historyMethod);
        };

        function scheduleSearch(event) {
            clearTimeout(searchTimer);
            pending?.abort();
            if (!event.isComposing) searchTimer = setTimeout(search, 200);
        }

        input.addEventListener('input', scheduleSearch);
        input.addEventListener('compositionend', scheduleSearch);
        input.form.addEventListener('submit', event => {
            event.preventDefault();
            search('pushState');
        });
    }

    document.addEventListener('change', event => {
        if (inListing(event.target) && event.target.matches('select, input[type="checkbox"]')) {
            refresh(formUrl(event.target.form), 'pushState');
        }
    });

    document.addEventListener('submit', event => {
        if (!listing.contains(event.target)) return;
        event.preventDefault();
        refresh(formUrl(event.target), 'pushState');
    });

    document.addEventListener('click', event => {
        if (event.defaultPrevented || event.button || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
        const link = event.target.closest('a[data-listing-link]');
        if (!link || !inListing(link)) return;
        event.preventDefault();
        refresh(new URL(link.href), 'pushState');
    });

    error.querySelector('button').addEventListener('click', () => retry());
    window.addEventListener('popstate', () => refresh(new URL(window.location.href)));
})();
