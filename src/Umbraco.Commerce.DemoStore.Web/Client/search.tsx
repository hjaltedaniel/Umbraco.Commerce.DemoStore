import { createEffect, createSignal, onCleanup, Show } from 'solid-js'
import { render } from 'solid-js/web'

export function mountSearch() {
    const dialog = document.querySelector<HTMLDialogElement>('#live-search')
    if (!dialog?.showModal || !dialog.dataset.url) return
    const action = dialog.dataset.url
    const flavours = document.querySelector<HTMLTemplateElement>('#search-flavours')!.content

    render(() => {
        let input!: HTMLInputElement
        let results!: HTMLDivElement
        let opener: HTMLElement
        let advanceFrom: HTMLElement | undefined
        let resumeAt: number | undefined
        const [request, setRequest] = createSignal<{ term: string, preview: boolean, highlight?: string }>()
        const [pending, setPending] = createSignal(false)
        const [announcement, announce] = createSignal('')
        const [previous, setPrevious] = createSignal<string>()
        const [completion, complete] = createSignal('')
        const [typed, setTyped] = createSignal('')
        const matches = () => results.querySelector<HTMLElement>('.live-matches')
        const suggestions = () => [...results.querySelectorAll<HTMLButtonElement>('[data-term]')]

        const search = (value: string, preview = false) => {
            advanceFrom = undefined
            input.value = value
            setTyped(value)
            complete('')
            resumeAt = undefined
            dialog.scrollTop = 0
            setPrevious(preview ? request()?.term : undefined)
            setRequest({ term: value.trim(), preview })
        }

        function highlight(target: EventTarget | null) {
            const term = target instanceof HTMLElement ? target.closest<HTMLElement>('[data-term]')?.dataset.term : null
            const current = request()
            if (!term || !current || current.preview || current.highlight === term || results.inert) return
            setRequest({ ...current, highlight: term })
        }

        const wide = matchMedia('(min-width: 901px)')
        function placeStories() {
            const shelf = matches()
            if (!shelf) return
            let rail = results.querySelector('.live-rail')
            if (!wide.matches) {
                const stories = rail?.querySelector('.journal-shelf')
                if (stories) shelf.append(stories)
                if (!rail?.childElementCount) rail?.remove()
                return
            }
            const stories = shelf.querySelector('.product-grid + .journal-shelf')
            if (!stories) return
            if (!rail) {
                rail = document.createElement('div')
                rail.className = 'live-rail'
                shelf.before(rail)
            }
            rail.append(stories)
        }
        wide.addEventListener('change', placeStories)
        onCleanup(() => wide.removeEventListener('change', placeStories))

        createEffect(() => {
            const query = request()
            if (!query) return
            const controller = new AbortController()
            const url = new URL(action, location.href)
            const term = query.highlight || query.term
            if (term) url.searchParams.set('q', term)
            if (query.preview || query.highlight) url.searchParams.set('preview', '1')
            const shelf = matches()
            const keepTerms = !!query.highlight && !!shelf
            const reuse = !!shelf && (keepTerms || query.preview) && shelf.dataset.query === term && !!shelf.querySelector('.live-heading')
            const update = () => {
                placeStories()
                const current = matches()
                if (current) {
                    current.inert = false
                    const titles = [...current.querySelectorAll('.tea-title')].map(title => title.textContent)
                    current.classList.toggle('same-tea', titles.length > 1 && new Set(titles).size === 1)
                }
                const shown = matches()?.dataset.query || ''
                const buttons = suggestions()
                for (const button of buttons) {
                    button.setAttribute('aria-pressed', String(button.dataset.term === shown))
                }
                const value = input.value
                complete(!query.preview && shown.toLowerCase().startsWith(value.toLowerCase()) ? shown.slice(value.length) : '')
                const count = matches()?.querySelector('.live-heading a')?.textContent?.match(/\d+/)?.[0]
                announce(count ? shown + ', ' + count + ' products. Use arrow keys to explore.'
                    : results.querySelector('.live-matches h2')?.textContent || results.textContent?.trim() || '')
                setPending(false)
                if (advanceFrom && document.activeElement === advanceFrom) {
                    current?.querySelector<HTMLElement>('.tea-link, .journal-result')?.focus()
                }
                advanceFrom = undefined
                if (resumeAt !== undefined) {
                    dialog.scrollTop = resumeAt
                    resumeAt = undefined
                }
            }
            if (reuse) {
                if (query.preview) {
                    results.querySelector('.live-terms')?.remove()
                    const rail = results.querySelector('.live-rail')
                    if (!rail?.childElementCount) rail?.remove()
                }
                update()
                return
            }
            complete('')
            if (keepTerms) shelf.inert = true
            setPending(true)
            announce('Searching…')
            const timer = window.setTimeout(async () => {
                try {
                    const response = await fetch(url, {
                        signal: controller.signal,
                        headers: { Accept: 'text/vnd.blendid.live-search+html' }
                    })
                    if (!response.ok) throw new Error()
                    const page = new DOMParser().parseFromString(await response.text(), 'text/html')
                    const fragment = page.querySelector('[data-live-fragment]')
                    const next = fragment?.querySelector('.live-matches')
                    if (!fragment || !next) throw new Error()
                    if (controller.signal.aborted) return
                    if (keepTerms) {
                        results.querySelector('.live-rail .journal-shelf')?.remove()
                        shelf.replaceWith(next)
                    } else results.replaceChildren(...fragment.childNodes)
                    update()
                } catch {
                    if (controller.signal.aborted) return
                    advanceFrom = undefined
                    input.focus()
                    results.textContent = 'Preview unavailable. Choose Search to open the full results.'
                    announce(results.textContent)
                    setPending(false)
                }
            }, query.highlight ? 90 : query.term && !query.preview ? 150 : 0)
            onCleanup(() => {
                clearTimeout(timer)
                controller.abort()
            })
        })

        const open = (event: Event, trigger = event.currentTarget as HTMLElement) => {
            event.preventDefault()
            opener = trigger
            const typing = opener instanceof HTMLInputElement && event.type === 'input' ? opener : null
            const value = typing ? typing.value
                : document.querySelector<HTMLInputElement>('#catalog-search-term')?.value || ''
            dialog.showModal()
            search(value)
            input.focus()
            if (typing) typing.value = ''
            else input.select()
        }

        const bindings = new AbortController()
        const options = { signal: bindings.signal }
        document.querySelectorAll('.phone-search, .mast-search, .quick-search input, .quick-search button').forEach(trigger => {
            trigger.setAttribute('aria-haspopup', 'dialog')
            trigger.addEventListener('click', open, options)
            if (trigger instanceof HTMLInputElement) {
                trigger.addEventListener('input', open, options)
                trigger.addEventListener('keydown', event => {
                    if (event.key === 'Enter') open(event)
                }, options)
            }
        })
        document.addEventListener('keydown', event => {
            if (!(event.metaKey || event.ctrlKey) || event.key.toLowerCase() !== 'k' || event.isComposing) return
            if (dialog.open) {
                event.preventDefault()
                input.focus()
                input.select()
            } else if (!document.querySelector('dialog[open]')) {
                open(event, document.activeElement as HTMLElement)
            }
        }, options)
        window.addEventListener('pagehide', () => {
            const liveSearch = dialog.open && request()
                ? { ...request(), previous: previous(), scroll: dialog.scrollTop }
                : null
            history.replaceState({ ...history.state, liveSearch }, '')
        }, options)
        window.addEventListener('pageshow', () => {
            const saved = history.state?.liveSearch
            if (saved && !dialog.open && performance.getEntriesByType('navigation')
                .some(entry => (entry as PerformanceNavigationTiming).type === 'back_forward')) {
                opener = document.querySelector<HTMLElement>('.phone-search, .mast-search, .quick-search input')!
                dialog.showModal()
                const term = saved.highlight || saved.term
                input.value = term
                setTyped(term)
                setPrevious(saved.highlight ? saved.term : saved.previous)
                resumeAt = saved.scroll
                setRequest({ term, preview: saved.preview || !!saved.highlight })
            }
            results.querySelectorAll<HTMLElement>('.tea-link img').forEach(image => image.style.removeProperty('view-transition-name'))
        }, options)
        dialog.addEventListener('close', () => {
            advanceFrom = undefined
            setRequest(undefined)
            complete('')
            setPending(false)
            results.replaceChildren()
            opener?.focus({ preventScroll: true })
        }, options)
        dialog.addEventListener('click', event => {
            const bounds = dialog.getBoundingClientRect()
            if (event.target === dialog && (event.clientY > bounds.bottom || event.clientY < bounds.top)) dialog.close()
        }, options)
        dialog.addEventListener('focusin', () => { advanceFrom = undefined }, options)
        dialog.addEventListener('keydown', event => {
            if (event.isComposing) return
            if (event.key === 'Escape') {
                event.preventDefault()
                dialog.close()
            }
            if (event.target === input && event.key === 'Tab' && !event.shiftKey && completion()
                && input.selectionStart === input.value.length) {
                event.preventDefault()
                search(input.value + completion(), true)
                return
            }
            if (!['ArrowDown', 'ArrowUp'].includes(event.key) || results.inert) return
            const choices: HTMLElement[] = [input, ...suggestions()]
            if (!pending()) {
                choices.push(...results.querySelectorAll<HTMLElement>('.gift-shortcut, .tea-link'))
                choices.push(...[...results.querySelectorAll<HTMLElement>('.journal-result')].filter(link => link.getClientRects().length))
            }
            const index = choices.indexOf(event.target as HTMLElement)
            if (index < 0 || choices.length === 1) return
            event.preventDefault()
            if (pending() && index === choices.length - 1 && event.key === 'ArrowDown') {
                advanceFrom = choices[index]
                return
            }
            choices[(index + (event.key === 'ArrowDown' ? 1 : -1) + choices.length) % choices.length]?.focus()
        }, options)
        onCleanup(() => bindings.abort())

        function select(event: MouseEvent) {
            if (!(event.target instanceof Element)) return
            const term = event.target.closest<HTMLElement>('[data-term]')?.dataset.term
            if (term) {
                search(term, true)
                if (matchMedia('(pointer: coarse)').matches) input.blur()
                else input.focus()
                return
            }
            const image = event.target.closest('.tea-link')?.querySelector('img')
            if (image && !event.ctrlKey && !event.metaKey && !event.shiftKey) {
                image.style.viewTransitionName = 'blendid-pack'
            }
        }

        return <>
            <div class="live-tools">
                {document.querySelector('.mast .brand')?.cloneNode(true)}
                <div>
                    <Show when={completion()}><span><kbd>Tab</kbd> Complete</span></Show>
                    <span><kbd>↑ ↓</kbd> Navigate</span>
                    <span><kbd>↵</kbd> Open</span>
                    <span><kbd>Esc</kbd> Close</span>
                </div>
            </div>
            <form role="search" action={action} onSubmit={event => {
                if (!input.value.trim()) {
                    event.preventDefault()
                    input.focus()
                }
            }}>
                <svg width="26" height="26" viewBox="0 0 24 24" aria-hidden="true"><circle cx="10" cy="10" r="7"/><path d="m15 15 6 6"/></svg>
                <div class="live-field">
                    <div aria-hidden="true" class="live-ghost"><span>{typed()}</span><span class="live-completion">{completion()}</span></div>
                    <input ref={input} name="q" type="search" aria-label="Search teas, gifts and stories" autocomplete="off" aria-autocomplete="both" aria-controls="live-options"
                    placeholder="Search teas & stories" required autofocus
                    onInput={e => { if (!e.isComposing) search(input.value) }}
                    onCompositionEnd={() => search(input.value)} />
                </div>
                <button type="button" class="live-clear" hidden={!request()?.term} onClick={() => {
                    search('')
                    input.focus()
                }}>Clear</button>
                <button type="submit" aria-label="Search">
                    <span>Search</span>
                    <svg width="22" height="22" viewBox="0 0 24 24" aria-hidden="true"><circle cx="10" cy="10" r="7"/><path d="m15 15 6 6"/></svg>
                </button>
                <button type="button" class="live-close" aria-label="Close search" onClick={() => dialog.close()}>
                    <svg width="24" height="24" viewBox="0 0 24 24" aria-hidden="true"><path d="M4 4l16 16M20 4 4 20"/></svg>
                </button>
            </form>
            <p class="live-status" role="status">{announcement()}</p>
            <div class="live-body" classList={{ 'live-typing': !!request()?.term, 'live-chosen': request()?.preview }}>
                <div>
                    <Show when={previous()}>
                        <button class="live-return" type="button" onClick={() => {
                            search(previous()!)
                            input.focus()
                        }}>
                            <svg width="18" height="18" viewBox="0 0 24 24" aria-hidden="true"><path d="M10 5 3 12l7 7M3 12h18"/></svg>
                            Back to suggestions
                        </button>
                    </Show>
                    <div id="live-options" class="live-results" ref={results} aria-busy={pending()}
                        inert={pending() && !request()?.highlight} onClick={select}
                        onFocusIn={event => highlight(event.target)}
                        onPointerMove={event => { if (event.pointerType === 'mouse') highlight(event.target) }}></div>
                </div>
                {flavours.firstElementChild}
            </div>
        </>
    }, dialog)
}
