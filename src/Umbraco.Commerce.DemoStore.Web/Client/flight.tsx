import { createEffect, createSignal } from 'solid-js'
import { render } from 'solid-js/web'

export function mountFlight(flight: HTMLElement) {
    const cups = [...flight.querySelectorAll<HTMLAnchorElement>('.cups a')]
    const picks = cups.map(cup => document.getElementById(cup.hash.slice(1))!)
    const photos = flight.querySelectorAll<HTMLImageElement>('.flight-photo')
    const compare = flight.querySelector<HTMLButtonElement>('.compare')!
    const comparison = flight.querySelector<HTMLElement>('.comparison')!
    const scene = flight.querySelector<HTMLElement>('.flight-scene')!
    // Remember the flavour, leaving the server free to recommend different teas.
    const comparisonKey = flight.id + '-comparison'
    const restored = cups.findIndex(cup => cup.className === history.state?.[comparisonKey])
    const initial = restored >= 0 ? restored : picks.findIndex((item, i) => item.dataset.selected || location.hash === '#' + flight.id + '-taste-' + cups[i].className)
    const [index, select] = createSignal(Math.max(initial, 0))
    const [all, setAll] = createSignal(restored >= 0)

    function expand(open: boolean) {
        history.replaceState({ ...history.state, [comparisonKey]: open ? cups[index()].className : null }, '')
        setAll(open)
    }

    function choose(i: number) {
        const next = (i + cups.length) % cups.length
        const url = new URL(location.href)
        url.hash = flight.id + '-taste-' + cups[next].className
        history.replaceState({ ...history.state, [comparisonKey]: null }, '', url)
        setAll(false)
        select(next)
    }

    cups.forEach((cup, i) => {
        cup.setAttribute('role', 'button')
        cup.onclick = event => {
            if (event.metaKey || event.ctrlKey) return
            event.preventDefault()
            choose(i)
        }
        cup.onkeydown = event => {
            if (event.key === ' ') {
                event.preventDefault()
                choose(i)
            }
        }
        for (const link of picks[i].querySelectorAll('a')) link.addEventListener('click', () => {
            const pack = picks[i].querySelector('img')!
            pack.style.viewTransitionName = 'blendid-pack'
        })
    })
    window.addEventListener('pageshow', () => picks.forEach(p => p.querySelector('img')!.style.viewTransitionName = ''))
    compare.onclick = () => {
        expand(!all())
        if (all()) {
            comparison.querySelector('h2')!.focus()
            comparison.scrollIntoView({ block: 'start' })
        }
    }
    comparison.querySelector('button')!.onclick = () => {
        expand(false)
        cups[index()].focus()
        flight.scrollIntoView()
    }

    let start = 0
    scene.ontouchstart = event => { start = event.touches[0].clientX }
    scene.ontouchend = event => {
        const dx = event.changedTouches[0].clientX - start
        if (Math.abs(dx) > 55) choose(index() - Math.sign(dx))
    }

    render(() => <>
        <button aria-label="Previous flavour" onClick={() => choose(index() - 1)}><Arrow /></button>
        <span>{index() + 1} / {cups.length}</span>
        <button aria-label="Next flavour" onClick={() => choose(index() + 1)}><Arrow /></button>
    </>, scene.querySelector('.flight-controls')!)

    let previous = -1
    createEffect(() => {
        const current = index()
        const comparing = all()
        flight.dataset.taste = cups[current].className
        compare.setAttribute('aria-expanded', String(comparing))
        compare.textContent = comparing ? 'Show selected tea' : 'Compare all ' + cups.length
        comparison.hidden = !comparing
        if (comparing) comparison.after(picks[current], ...picks.filter((_, i) => i !== current))
        cups.forEach((cup, i) => {
            const active = i === current
            cup.setAttribute('aria-pressed', String(active))
            picks[i].hidden = !active && !comparing
            picks[i].querySelector<HTMLElement>('.your-pick')!.hidden = !active || !comparing
            photos[i].style.zIndex = active ? '2' : i === previous ? '1' : '0'
        })
        if (previous !== -1 && previous !== current && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
            photos.forEach(photo => photo.getAnimations().forEach(animation => animation.cancel()))
            photos[current].animate([
                { clipPath: 'circle(0% at 49% 46%)', transform: 'scale(1.09)' },
                { clipPath: 'circle(80% at 49% 46%)', transform: 'scale(1)' }
            ], { duration: 650, easing: 'cubic-bezier(.16,1,.3,1)' })
            picks[current].animate([{ transform: 'translateY(12px)', opacity: .2 }, {}], { duration: 330, easing: 'ease-out' })
        }
        previous = current
    })
}

function Arrow() {
    return <svg width="26" height="22" viewBox="0 0 26 22" fill="none" stroke="currentColor" stroke-width="1.6" aria-hidden="true">
        <path d="M1 11h23M15 2l9 9-9 9" />
    </svg>
}
