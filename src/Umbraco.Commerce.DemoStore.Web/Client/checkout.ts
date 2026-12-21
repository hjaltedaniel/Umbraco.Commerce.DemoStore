import { createEffect, createSignal } from 'solid-js'

export function mountCheckout() {
    const checkout = document.querySelector<HTMLElement>('.checkout')
    if (!checkout) return

    const toggle = checkout.querySelector<HTMLButtonElement>('#order-summary-toggle')!
    const summary = checkout.querySelector<HTMLElement>('#order-summary')!
    const compact = matchMedia('(max-width: 1023px)')
    const [mobile, setMobile] = createSignal(compact.matches)
    const [expanded, setExpanded] = createSignal(!!summary.querySelector('.field-validation-error'))
    compact.onchange = () => setMobile(compact.matches)
    toggle.onclick = () => setExpanded(open => !open)
    createEffect(() => {
        const open = !mobile() || expanded()
        toggle.hidden = !mobile()
        toggle.setAttribute('aria-expanded', String(open))
        summary.hidden = !open
    })

    if (summary.querySelector('#discount-status')) {
        const next = checkout.querySelector<HTMLButtonElement>('main button[type=submit]')!
        // Keep the address form mounted while Commerce recalculates totals and available steps.
        async function updateCode(url: string, data?: FormData) {
            if (next.disabled) return
            next.disabled = true
            summary.setAttribute('aria-busy', 'true')
            summary.querySelector('#discount-status')!.textContent = 'Updating your order…'
            try {
                const response = await fetch(url, data ? { method: 'POST', body: data } : { cache: 'no-store' })
                if (!response.ok) throw new Error()
                const page = new DOMParser().parseFromString(await response.text(), 'text/html')
                if (!page.querySelector('#discount-code')) throw new Error()
                for (const selector of ['#order-summary', '#order-summary-toggle', '.checkout-steps', '#checkout-context']) {
                    checkout!.querySelector(selector)!.replaceChildren(...page.querySelector(selector)!.childNodes)
                }
                const code = summary.querySelector<HTMLInputElement>('#discount-code')!
                const error = summary.querySelector('.field-validation-error')
                if (error) {
                    code.value = String(data?.get('code') ?? '')
                    code.setAttribute('aria-invalid', 'true')
                    error.id = 'discount-error'
                    code.setAttribute('aria-describedby', error.id)
                }
                summary.querySelector('details')!.open = true
                summary.querySelector('#discount-status')!.textContent = error ? '' : data ? 'Code applied.' : 'Code removed.'
                if (!summary.hidden) code.focus({ preventScroll: true })
            } catch {
                summary.querySelector('#discount-status')!.textContent = 'Couldn’t confirm the update. Check your total before continuing.'
            } finally {
                summary.removeAttribute('aria-busy')
                next.disabled = false
            }
        }
        summary.addEventListener('submit', event => {
            if (!(event.target instanceof HTMLFormElement)) return
            event.preventDefault()
            void updateCode(event.target.action, new FormData(event.target))
        })
        summary.addEventListener('click', event => {
            const link = event.target instanceof Element && event.target.closest<HTMLAnchorElement>('.checkout-discount a')
            if (!link) return
            event.preventDefault()
            void updateCode(link.href)
        })
    }

    const same = checkout.querySelector<HTMLInputElement>('[name=shippingSameAsBilling]')
    if (same) {
        const fields = [...checkout.querySelectorAll<HTMLInputElement>('.address-field input')]
        let failedSubmit = false
        for (const field of fields) {
            const error = document.createElement('span')
            error.className = 'address-error'
            error.id = field.name + '-error'
            field.after(error)
            field.setAttribute('aria-describedby', error.id)
            function validate() {
                error.textContent = field.validity.valueMissing
                    ? 'Enter your ' + field.labels![0].firstChild!.textContent!.trim().toLowerCase() + '.'
                    : field.validity.typeMismatch ? 'Enter an email like name@example.com.' : ''
                field.setAttribute('aria-invalid', String(!field.validity.valid))
            }
            field.oninvalid = event => {
                event.preventDefault()
                failedSubmit = true
                validate()
                if (field === fields.find(input => !input.validity.valid)) {
                    field.focus({ preventScroll: true })
                    field.labels![0].scrollIntoView({ block: 'center' })
                }
            }
            field.oninput = () => { if (failedSubmit) validate() }
        }
        const address = checkout.querySelector<HTMLElement>('#shipping-info')!
        const [shared, setShared] = createSignal(same.checked)
        same.onchange = () => setShared(same.checked)
        createEffect(() => {
            address.hidden = shared()
            for (const field of address.querySelectorAll<HTMLInputElement>('input, select')) {
                field.required = !shared() && !field.name.endsWith('Line2') && !field.name.endsWith('Telephone')
            }
        })
    }

    const choices = [...checkout.querySelectorAll<HTMLInputElement>('[name=shippingMethod]')]
    if (choices.length) {
        const [rate, setRate] = createSignal(choices.find(choice => choice.checked))
        for (const choice of choices) choice.onchange = () => setRate(choice)
        const option = checkout.querySelector<HTMLInputElement>('[name=shippingOptionId]')!
        createEffect(() => {
            const selected = rate()
            option.value = selected?.dataset.optionId || ''
            const estimate = selected?.dataset.estimate
            if (!estimate) return
            const preview = summary.querySelector<HTMLElement>('[data-rate-preview]')
            if (preview) {
                preview.hidden = false
                preview.querySelector('span')!.textContent = selected.dataset.method || ''
                preview.querySelector('strong')!.textContent = selected.dataset.cost || ''
            }
            for (const amount of checkout.querySelectorAll('[data-checkout-amount]')) amount.textContent = estimate
            for (const label of checkout.querySelectorAll('[data-checkout-label]')) label.textContent = 'Estimated total'
        })
    }

    const terms = checkout.querySelector<HTMLInputElement>('#acceptTerms')
    const submit = checkout.querySelector<HTMLButtonElement>('#continue')
    if (terms && submit) {
        const [accepted, setAccepted] = createSignal(terms.checked)
        terms.onchange = () => setAccepted(terms.checked)
        createEffect(() => { submit.disabled = !accepted() })
    }

    const forms = checkout.querySelectorAll('main form')
    for (const form of forms) {
        form.addEventListener('submit', event => {
            if (form.hasAttribute('aria-busy')) event.preventDefault()
            else if (!event.defaultPrevented) form.setAttribute('aria-busy', 'true')
        })
    }
    window.addEventListener('pageshow', event => {
        if (!event.persisted) return
        forms.forEach(form => form.removeAttribute('aria-busy'))
        for (const field of checkout.querySelectorAll('input:checked, #acceptTerms, [name=shippingSameAsBilling]'))
            field.dispatchEvent(new Event('change'))
    })
}
