import '@fontsource/instrument-serif/latin-400.css'
import '@fontsource/instrument-serif/latin-400-italic.css'
import { mountCatalog } from './catalog'
import { mountCart } from './cart'
import { mountCheckout } from './checkout'
import { mountSearch } from './search'
import { mountBag } from './bag'
import { mountFlight } from './flight'
import { mountEngagement, mountFavorites } from './engagement'
import { createEffect, createSignal } from 'solid-js'
import './shop.css'

mountCatalog()
mountCart()
mountCheckout()
mountSearch()
mountBag()
const engagement = document.querySelector<HTMLElement>('.engagement')
if (engagement) {
    mountEngagement(engagement)
    window.addEventListener('pageshow', event => { if (event.persisted) mountEngagement(engagement) })
}
document.querySelectorAll<HTMLElement>('.favorites').forEach(mountFavorites)
document.querySelectorAll<HTMLElement>('.tasting-flight').forEach(mountFlight)

const options = document.querySelectorAll<HTMLInputElement>('.tea-option input')
const selected = [...options].find(option => option.checked)
if (selected) {
    const image = document.querySelector<HTMLImageElement>('.product-image')
    const submit = document.querySelector('#add-to-cart')!
    const caption = document.querySelector('.gallery-pack')
    const [pack, choose] = createSignal(selected)
    createEffect(() => {
        const option = pack()
        submit.textContent = 'Add to basket · ' + option.closest('label')!.querySelector('strong')!.textContent + ' each'
        const label = option.closest('label')!.querySelector('span')?.textContent
        if (caption && label) caption.textContent = label
        const src = option.dataset.gallery || option.dataset.image
        if (image && src) image.src = src
        if (option !== selected || new URLSearchParams(location.search).has('pack')) {
            const url = new URL(location.href)
            url.searchParams.set('pack', option.value)
            if (url.href !== location.href) history.replaceState(history.state, '', url)
        }
    })
    options.forEach(option => option.addEventListener('change', () => {
        choose(option)
        if (!matchMedia('(prefers-reduced-motion: reduce)').matches)
            image?.animate([{ transform: 'translateY(7px) scale(.96)', opacity: .7 }, {}], { duration: 300, easing: 'ease-out' })
    }))
}

