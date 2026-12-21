import { createEffect, createSignal } from 'solid-js'
import { render } from 'solid-js/web'
import './cart.css'

type Totals = { count: number, subtotal: string, totals: Record<string, string> }

export function mountCart() {
    const cart = document.querySelector<HTMLElement>('.basket')
    const form = cart?.closest('form')
    const undo = document.querySelector('.basket-undo')?.closest('form')
    if (!cart || !form) {
        undo?.addEventListener('submit', () => { undo.querySelector('button')!.disabled = true })
        return
    }

    const retry = cart.querySelector<HTMLButtonElement>('#basket-update')!
    const subtotal = cart.querySelector<HTMLElement>('#basket-subtotal')!
    const lines = [...cart.querySelectorAll<HTMLElement>('[data-line-total]')]
    const count = document.querySelector<HTMLElement>('.mast .basket-count')!
    const [state, setState] = createSignal<'saved' | 'pending' | 'invalid' | 'failed'>('saved')
    const [totals, setTotals] = createSignal<Totals>()

    render(() => {
        createEffect(() => {
            cart.setAttribute('aria-busy', String(state() === 'pending'))
            cart.toggleAttribute('data-error', state() === 'failed' || state() === 'invalid')
            retry.hidden = state() !== 'failed'
        })
        createEffect(() => {
            const result = totals()
            if (!result) return
            for (const cell of lines) cell.textContent = result.totals[cell.dataset.lineTotal!]
            count.textContent = String(result.count)
            subtotal.textContent = result.subtotal
            if (!matchMedia('(prefers-reduced-motion: reduce)').matches)
                subtotal.animate([{ opacity: .4, transform: 'translateY(5px)' }, {}], { duration: 230, easing: 'ease-out' })
        })
        const message = () => {
            switch (state()) {
                case 'pending': return 'Updating basket…'
                case 'invalid': return 'Enter a whole quantity of at least one.'
                case 'failed': return 'Could not save your changes. Select Update basket to retry.'
                case 'saved': return totals() ? 'Basket updated · ' + totals()!.subtotal : ''
            }
        }
        return <>{message()}</>
    }, cart.querySelector('#basket-status')!)

    for (const group of cart.querySelectorAll('.basket-quantity')) {
        const input = group.querySelector<HTMLInputElement>('input[type=number]')!
        const [less, more] = group.querySelectorAll('button')
        less.hidden = more.hidden = false
        const sync = () => less.disabled = input.valueAsNumber <= 1
        sync()
        input.addEventListener('input', sync)
        for (const button of [less, more]) {
            button.onclick = () => {
                if (button === less) input.stepDown()
                else input.stepUp()
                input.dispatchEvent(new Event('input', { bubbles: true }))
            }
        }
    }

    let timer: number
    let revision = 0
    let saving: Promise<void> | undefined
    // A single writer drains edits made during the previous request.
    async function drain() {
        while (state() === 'pending') {
            const sent = revision
            try {
                const response = await fetch(form!.action, {
                    method: 'POST', body: new FormData(form!), headers: { Accept: 'application/json' }
                })
                if (!response.ok) throw new Error()
                const result: Totals = await response.json()
                if (sent !== revision) continue
                if (!result.subtotal || lines.some(line => !result.totals[line.dataset.lineTotal!])) throw new Error()
                setTotals(result)
                setState('saved')
            } catch {
                if (sent === revision) setState('failed')
            }
        }
    }
    function flush() {
        clearTimeout(timer)
        return saving ??= drain().finally(() => { saving = undefined })
    }
    form.oninput = () => {
        clearTimeout(timer)
        revision++
        setState(form.checkValidity() ? 'pending' : 'invalid')
        if (state() === 'pending') timer = window.setTimeout(flush, 230)
    }

    let leaving = false
    const leave = async (event: Event, navigate: () => void) => {
        event.preventDefault()
        if (leaving || !form.reportValidity()) return
        leaving = true
        await flush()
        if (state() === 'saved') navigate()
        else leaving = false
    }
    document.addEventListener('click', event => {
        const link = event.target instanceof Element && event.target.closest('a')
        if (!link || event.defaultPrevented || event.ctrlKey || event.metaKey || event.shiftKey || link.target) return
        if (state() !== 'saved' || link.matches('.cart-remove')) {
            void leave(event, () => location.assign(link.href))
        }
    })
    undo?.addEventListener('submit', event => void leave(event, () => undo.submit()))
    for (const change of document.querySelectorAll<HTMLFormElement>('form.pack-change')) {
        change.onsubmit = event => {
            if (leaving) {
                event.preventDefault()
                return
            }
            // Let the browser include the clicked pack in the original submission.
            if (state() === 'saved' && !saving) {
                leaving = true
                return
            }
            const button = event.submitter
            // The browser ignores requestSubmit while the original submit is dispatching.
            void leave(event, () => window.setTimeout(() => {
                leaving = false
                change.requestSubmit(button ?? undefined)
            }, 0))
        }
    }
    form.onsubmit = event => {
        if (event.submitter?.id === 'basket-update') {
            event.preventDefault()
            setState('pending')
            void flush()
            return
        }
        // Native checkout re-posts every quantity. Never race it against a pending save.
        if (leaving) {
            event.preventDefault()
            return
        }
        clearTimeout(timer)
        if (!saving) {
            leaving = true
            return
        }
        void leave(event, () => {
            leaving = false
            form.requestSubmit(event.submitter ?? undefined)
        })
    }
    window.addEventListener('pageshow', () => { leaving = false })
}
