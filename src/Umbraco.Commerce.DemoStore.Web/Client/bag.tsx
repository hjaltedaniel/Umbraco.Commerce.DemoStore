import { createEffect, createSignal, onCleanup, Show } from 'solid-js'
import { render } from 'solid-js/web'
import './bag.css'

type Receipt = {
    name: string
    attributes: string
    quantity: number
    unitPrice: string
    count: number
    subtotal: string
    image?: string
    reference: string
}

export function mountBag() {
    const basket = document.querySelector<HTMLAnchorElement>('.mast-basket')
    if (!basket || !window.HTMLDialogElement) return

    const root = document.createElement('div')
    document.body.append(root)
    render(() => <Bag url={basket.href} />, root)
}

function Bag(props: { url: string }) {
    const [receipt, setReceipt] = createSignal<Receipt>()
    const [error, setError] = createSignal('')
    let dialog!: HTMLDialogElement
    let pending = false
    let offers!: HTMLDivElement

    createEffect(() => {
        const item = receipt()
        offers.replaceChildren()
        offers.hidden = true
        if (!item) return
        const url = new URL(props.url)
        url.searchParams.set('powerstep', item.reference)
        const controller = new AbortController()
        onCleanup(() => controller.abort())
        void fetch(url, {
            signal: controller.signal,
            headers: { Accept: 'text/vnd.blendid.powerstep+html' }
        }).then(async response => {
            if (!response.ok) return
            const page = new DOMParser().parseFromString(await response.text(), 'text/html')
            const rows = page.querySelectorAll('.bag-offer')
            if (!rows.length || controller.signal.aborted) return
            offers.replaceChildren(...rows)
            offers.hidden = false
        }).catch(() => { /* The receipt remains usable without suggestions. */ })
    })

    async function add(event: SubmitEvent) {
        const form = event.target
        if (!(form instanceof HTMLFormElement) || !form.matches('.pick form, .tea-order form, [data-add-pack], .bag-offer form')) return
        event.preventDefault()
        if (pending) return
        const data = new FormData(form)
        const offer = form.closest('.bag-offer')
        const image = offer?.querySelector('img')?.src || form.querySelector<HTMLInputElement>('.tea-option input:checked')?.dataset.image
            || (form.closest('.pick') || document).querySelector<HTMLImageElement>('.pick-tea img, .product-image')?.src
        pending = true
        form.setAttribute('aria-busy', 'true')
        setError('')
        if (!offer) setReceipt(undefined)
        try {
            const response = await fetch(form.action, {
                method: 'POST',
                headers: { Accept: 'application/json' },
                body: data,
                redirect: 'error'
            })
            if (response.status === 422) {
                setError('This pack could not be added. Check the quantity or choose another pack.')
            } else {
                if (!response.ok) throw new Error()
                const item: Receipt = await response.json()
                if (!offer || dialog.open) {
                    setReceipt({ ...item, image, reference: String(data.get('productReference')) })
                }
                const count = document.querySelector('.mast-basket .basket-count')
                if (count) count.textContent = String(item.count)
            }
        } catch {
            setError('We couldn’t confirm the update. Check your basket before trying again.')
        } finally {
            pending = false
            form.removeAttribute('aria-busy')
        }
        if (!offer) dialog.showModal()
        else if (dialog.open) {
            dialog.scrollTop = 0
            dialog.querySelector('button')?.focus()
        }
    }

    document.addEventListener('submit', add)
    onCleanup(() => document.removeEventListener('submit', add))
    const close = () => dialog.close()
    return (
        <dialog ref={dialog} class="bag-drawer" aria-labelledby="bag-title" onClose={() => setReceipt(undefined)}
            onClick={event => { if (event.target === dialog) close() }}>
            <div class="bag-sheet">
                <header>
                    <h2 id="bag-title">{error() ? 'Basket update' : 'Added to basket'}</h2>
                    <button type="button" aria-label="Close basket" onClick={close}>
                        <svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true">
                            <path stroke="currentColor" stroke-width="1.8" d="M4 4l16 16M20 4 4 20"/>
                        </svg>
                    </button>
                </header>
                <Show when={error()}><p role="alert">{error()}</p></Show>
                <Show when={receipt()} keyed>
                    {item => <>
                        <div class="bag-product" role="status">
                            <Show when={item.image}><img src={item.image} alt="" /></Show>
                            <h3>{item.name}</h3>
                            <Show when={item.attributes}><p>{item.attributes}</p></Show>
                            <p>{item.quantity} added · {item.unitPrice} each</p>
                        </div>
                        <div class="bag-total">
                            <span>Subtotal · {item.count} {item.count === 1 ? 'item' : 'items'}</span>
                            <strong>{item.subtotal}</strong>
                        </div>
                    </>}
                </Show>
                <a class="bag-view" href={props.url}>View basket</a>
                <button class="bag-continue" type="button" onClick={close}>Continue shopping</button>
                <section class="bag-pairings" aria-labelledby="bag-pairings-title">
                    <h2 id="bag-pairings-title">You might also like</h2>
                    <div ref={offers} hidden />
                </section>
            </div>
        </dialog>
    )
}
