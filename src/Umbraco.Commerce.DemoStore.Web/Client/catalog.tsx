import { createEffect, createSignal, For, onCleanup, Show } from 'solid-js'
import { render } from 'solid-js/web'

type Update = { url: URL, history?: 'pushState' | 'replaceState', delay?: number, page?: boolean }

function formUrl(form: HTMLFormElement) {
    const url = new URL(form.action)
    for (const [name, value] of new FormData(form)) {
        if (typeof value === 'string' && value && !(name === 'sort' && value === 'relevance'))
            url.searchParams.append(name, value)
    }
    const upper = form.elements.namedItem('maxPrice')
    if (upper instanceof HTMLInputElement && upper.value === upper.max) url.searchParams.delete('maxPrice')
    if (url.searchParams.get('minPrice') === '0') url.searchParams.delete('minPrice')
    return url
}

function positions(listing: HTMLElement) {
    return new Map([...listing.querySelectorAll<HTMLAnchorElement>('.catalog-results .tea-link')]
        .map(link => [link.pathname, link.getBoundingClientRect()]))
}

function animateResults(listing: HTMLElement, before: Map<string, DOMRect>) {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return
    const after = positions(listing)
    for (const link of listing.querySelectorAll<HTMLAnchorElement>('.catalog-results .tea-link')) {
        const from = before.get(link.pathname)
        const to = after.get(link.pathname)!
        if (to.top > innerHeight || to.bottom < 0) continue
        const start = from && from.top < innerHeight && from.bottom > 0
            ? { transform: 'translate(' + (from.left - to.left) + 'px,' + (from.top - to.top) + 'px)' }
            : { opacity: .3, transform: 'translateY(14px)' }
        link.animate([start, { opacity: 1, transform: 'translate(0)' }],
            { duration: 330, easing: 'cubic-bezier(.16,1,.3,1)' })
    }
}

export function mountCatalog() {
    const root = document.getElementById('catalog-tools')
    const initial = document.getElementById('catalog-listing')
    if (!root || !initial) return
    let listing = initial
    const input = document.querySelector<HTMLInputElement>('#catalog-search-term')
    const desktop = matchMedia('(min-width: 1024px)')
    const filters = () => listing.querySelector<HTMLDetailsElement>('#catalog-filters')
    const selected = () => [...listing.querySelectorAll<HTMLInputElement>('.catalog-option input:checked')]
    const count = () => listing.querySelector<HTMLElement>('#catalog-result-count')
    function expand(button: Element, open: boolean) {
        button.setAttribute('aria-expanded', String(open))
        button.textContent = open ? 'Show less' : 'Show more'
    }
    function enhance(open: boolean) {
        listing.dataset.listingEnhanced = ''
        const panel = filters()
        if (panel) panel.open = open
    }
    enhance(desktop.matches)

    render(() => {
        const [request, update] = createSignal<Update>()
        const [applied, setApplied] = createSignal(selected())
        const [failed, setFailed] = createSignal(false)
        const [message, announce] = createSignal('')
        const bindings = new AbortController()
        const options = { signal: bindings.signal }
        onCleanup(() => bindings.abort())

        function apply(form: HTMLFormElement) {
            setApplied(selected())
            update({ url: formUrl(form), history: 'pushState' })
        }
        function remove(box: HTMLInputElement) {
            box.checked = false
            apply(box.form!)
            count()?.focus({ preventScroll: true })
        }

        createEffect(() => {
            const action = request()
            if (!action) return
            const controller = new AbortController()
            const { signal } = controller
            setFailed(false)
            listing.setAttribute('aria-busy', 'true')
            announce('Updating products…')
            const timer = window.setTimeout(async () => {
                try {
                    const response = await fetch(action.url, {
                        signal, headers: { Accept: 'text/vnd.blendid.product-listing+html' }
                    })
                    if (!response.ok) throw new Error()
                    const html = new DOMParser().parseFromString(await response.text(), 'text/html')
                    const next = html.getElementById('catalog-listing')
                    if (signal.aborted) return
                    if (!next) throw new Error()

                    const active = document.activeElement
                    const focused = active && listing.contains(active) ? active.id : null
                    const opened = filters()?.open ?? desktop.matches
                    const offset = filters()?.scrollTop ?? 0
                    const before = positions(listing)
                    for (const button of listing.querySelectorAll('.catalog-more[aria-expanded="true"]')) {
                        const replacement = next.querySelector('#' + button.id)
                        if (replacement) expand(replacement, true)
                    }
                    listing.replaceWith(next)
                    listing = next
                    enhance(opened)
                    const panel = filters()
                    if (panel) panel.scrollTop = offset
                    if (action.history && location.href !== action.url.href)
                        history[action.history](null, '', action.url)
                    if (input && input.value.trim() !== (action.url.searchParams.get('q') ?? ''))
                        input.value = action.url.searchParams.get('q') ?? ''
                    setApplied(selected())
                    const total = count()
                    if (focused !== null)
                        (document.getElementById(focused) ?? total ?? input)?.focus({ preventScroll: true })
                    if (action.page || (desktop.matches && listing.getBoundingClientRect().top < -80))
                        listing.scrollIntoView({ block: 'start' })
                    announce(total?.textContent || listing.querySelector('h2')?.textContent || '')
                    animateResults(listing, before)
                } catch {
                    if (!signal.aborted) {
                        setFailed(true)
                        announce('')
                    }
                } finally {
                    if (!signal.aborted) listing.removeAttribute('aria-busy')
                }
            }, action.delay)
            onCleanup(() => {
                clearTimeout(timer)
                controller.abort()
            })
        })

        desktop.addEventListener('change', () => enhance(desktop.matches || !!filters()?.contains(document.activeElement)), options)
        window.addEventListener('popstate', () => update({ url: new URL(location.href) }), options)
        if (input?.form) {
            const search = (submit = false) => {
                const term = input.value.trim()
                const url = new URL(term ? location.href : input.form!.action)
                if (term) {
                    if (term !== url.searchParams.get('q')) url.searchParams.delete('p')
                    url.searchParams.set('q', term)
                }
                update({ url, history: submit ? 'pushState' : 'replaceState', delay: submit ? 0 : 200 })
            }
            input.addEventListener('input', event => { if (!(event instanceof InputEvent && event.isComposing)) search() }, options)
            input.addEventListener('compositionend', () => search(), options)
            input.form.addEventListener('submit', event => { event.preventDefault(); search(true) }, options)
        }
        document.addEventListener('input', ({ target }) => {
            if (!(target instanceof HTMLInputElement) || target.type !== 'range' || !listing.contains(target)) return
            const price = target.closest<HTMLElement>('.catalog-price')!
            const lower = price.querySelector<HTMLInputElement>('#catalog-minPrice')!
            const upper = price.querySelector<HTMLInputElement>('#catalog-maxPrice')!
            if (lower.valueAsNumber > upper.valueAsNumber)
                target.value = target === lower ? upper.value : lower.value
            price.querySelector('output[for="' + target.id + '"]')!.textContent =
                target === upper && upper.value === upper.max ? 'Any price' : price.dataset.symbol + target.value
        }, options)
        document.addEventListener('change', ({ target }) => {
            if ((target instanceof HTMLSelectElement || target instanceof HTMLInputElement) &&
                listing.contains(target) && target.form) apply(target.form)
        }, options)
        document.addEventListener('submit', event => {
            if (event.target instanceof HTMLFormElement && event.target.id === 'catalog-form') {
                event.preventDefault()
                apply(event.target)
            }
        }, options)
        document.addEventListener('click', event => {
            const target = event.target
            if (!(target instanceof Element) || !listing.contains(target) || event.defaultPrevented ||
                event.button || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
            const panel = filters()
            const more = target.closest('.catalog-more')
            if (more) expand(more, more.getAttribute('aria-expanded') !== 'true')
            if (target.closest('#catalog-filter-toggle') && panel && !panel.open && !desktop.matches) {
                requestAnimationFrame(() => panel.scrollIntoView({ block: 'start' }))
            }
            if (target.closest('.show-results') && panel) {
                panel.open = false
                document.getElementById('catalog-results')?.focus({ preventScroll: true })
                const destination = root.querySelector('.catalog-applied') ?? listing
                destination.scrollIntoView()
            }
            const link = target.closest<HTMLAnchorElement>('a[data-listing-link]')
            if (link) {
                event.preventDefault()
                update({ url: new URL(link.href), history: 'pushState', page: !!link.rel })
            }
            const image = target.closest('.tea-link')?.querySelector('img')
            if (image) image.style.viewTransitionName = 'blendid-pack'
        }, options)
        window.addEventListener('pageshow', () => listing.querySelectorAll('img').forEach(image => image.style.removeProperty('view-transition-name')), options)

        return <>
            <p class="catalog-visually-hidden" role="status">{message()}</p>
            <Show when={failed()}>
                <div class="catalog-refresh-error" role="alert">
                    The results could not be updated.
                    <button type="button" onClick={() => update({ ...request()! })}>Retry</button>
                </div>
            </Show>
            <Show when={applied().length}>
                <div class="catalog-applied" role="group" aria-label="Active filters">
                    <For each={applied()}>{box => {
                        const label = box.nextElementSibling!.textContent!.trim()
                        return <button type="button" aria-label={'Remove ' + label} onClick={() => remove(box)}>
                            {label}
                            <svg width="16" height="16" viewBox="0 0 16 16" aria-hidden="true">
                                <path d="M3 3l10 10M13 3L3 13" stroke="currentColor" stroke-width="1.5" />
                            </svg>
                        </button>
                    }}</For>
                </div>
            </Show>
        </>
    }, root)
}
