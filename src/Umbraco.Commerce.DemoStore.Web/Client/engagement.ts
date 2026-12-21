type Preferences = { sentiment: string | null, favorite: boolean }

export async function mountEngagement(group: HTMLElement) {
    const url = group.dataset.url!
    const local = group.dataset.storage === 'local'
    const buttons = group.querySelectorAll('button')
    const status = group.querySelector<HTMLElement>('[role=status]')!
    let state: Preferences = { sentiment: null, favorite: false }

    function render() {
        for (const button of buttons) {
            const pressed = button.value === 'Favorite' ? state.favorite : state.sentiment === button.value
            button.setAttribute('aria-pressed', String(pressed))
            button.disabled = false
        }
    }

    group.hidden = false
    status.textContent = ''
    buttons.forEach(button => button.disabled = true)
    try {
        if (local) {
            const saved = localStorage.getItem(url)
            if (saved) state = JSON.parse(saved)
        } else {
            const response = await fetch(url)
            if (!response.ok) throw new Error()
            state = await response.json()
        }
        render()
    } catch {
        status.textContent = 'Could not load preferences. Refresh to try again.'
        return
    }

    for (const button of buttons) {
        button.onclick = async () => {
            if (group.ariaBusy === 'true') return
            const next = { ...state }
            let change = button.value
            if (change === 'Favorite') {
                next.favorite = !state.favorite
                if (!next.favorite) change = 'Unfavorite'
            } else {
                if (state.sentiment === change) change = 'Neutral'
                next.sentiment = change
            }

            status.textContent = ''
            group.ariaBusy = 'true'
            try {
                await save(group, url, change, next)
                state = next
            } catch {
                status.textContent = 'Could not save your preference. Try again.'
            }
            group.ariaBusy = 'false'
            render()
        }
    }
}

function formData(container: HTMLElement) {
    const token = container.querySelector<HTMLInputElement>('input[type=hidden]')!
    return new URLSearchParams({ [token.name]: token.value })
}

async function save(container: HTMLElement, url: string, change: string, next?: Preferences) {
    if (container.dataset.storage === 'local') {
        const state = next ?? { ...JSON.parse(localStorage.getItem(url) || '{}'), favorite: false }
        localStorage.setItem(url, JSON.stringify(state))
        return
    }
    const body = formData(container)
    body.set('change', change)
    const response = await fetch(url, { method: 'POST', body })
    if (response.status !== 204) throw new Error()
}

export function mountFavorites(page: HTMLElement) {
    const lists = page.querySelector<HTMLElement>('.favorite-lists')!
    const empty = page.querySelector<HTMLElement>('[data-favorites-empty]')!
    const status = page.querySelector<HTMLElement>('[role=status]')!
    const retry = page.querySelector<HTMLButtonElement>('.favorites-retry')!

    async function load() {
        lists.replaceChildren()
        empty.hidden = true
        retry.hidden = true
        status.textContent = 'Loading favorites…'
        try {
            const body = formData(page)
            if (page.dataset.storage === 'local') {
                const prefix = page.dataset.engagement!
                for (const url of Object.keys(localStorage)) {
                    if (url.startsWith(prefix) && JSON.parse(localStorage.getItem(url)!)?.favorite)
                        body.append('keys', url.slice(prefix.length))
                }
            }
            const response = await fetch(page.dataset.url!, { method: 'POST', body })
            if (!response.ok || response.redirected) throw new Error()
            lists.innerHTML = await response.text()
            status.textContent = ''
            empty.hidden = !!lists.childElementCount
        } catch {
            status.textContent = 'Could not load favorites.'
            retry.hidden = false
        }
    }

    lists.addEventListener('click', async event => {
        const button = (event.target as Element).closest('button')
        if (!button || button.ariaBusy === 'true') return
        const item = button.closest<HTMLElement>('[data-favorite-item]')!
        const section = item.parentElement!
        button.ariaBusy = 'true'
        status.textContent = ''
        try {
            await save(page, item.dataset.favoriteItem!, 'Unfavorite')
            const buttons = [...lists.querySelectorAll('button')]
            const index = buttons.indexOf(button)
            item.remove()
            const count = section.querySelectorAll('article').length
            if (count) section.querySelector('h2 span')!.textContent = String(count)
            else section.remove()
            empty.hidden = !!lists.childElementCount
            const next = buttons[index + 1] ?? buttons[index - 1] ?? empty.querySelector('a')
            next?.focus()
        } catch {
            button.ariaBusy = 'false'
            status.textContent = 'Could not remove this favorite. Try again.'
        }
    })
    retry.onclick = load
    window.addEventListener('pageshow', event => { if (event.persisted) load() })
    load()
}
