if (document.querySelector('#journal-data')) mountFeed()

function mountFeed() {
    const stories = JSON.parse(document.querySelector('#journal-data').textContent)
    const feed = document.querySelector('.journal-feed')
    const more = document.querySelector('.journal-more')
    const focus = document.querySelector('.journal-focus')
    const card = feed.firstElementChild
    let queue = stories.slice(feed.childElementCount)
    let selected

    // Relewise can rank stories differently on return. Restore the visible batch in its original order.
    window.addEventListener('pagehide', () => {
        const visible = [...feed.querySelectorAll('h2 a')].map(link => link.getAttribute('href'))
        history.replaceState({ ...history.state, journal: { seed: selected?.url, visible } }, '')
    })

    function append(manual, count = 9) {
        const start = feed.childElementCount
        for (const story of queue.splice(0, count)) {
            const item = card.cloneNode(true)
            item.querySelector('img')?.remove()
            if (story.photo) {
                const image = new Image()
                image.alt = ''
                image.loading = 'lazy'
                image.src = story.photo
                item.prepend(image)
            }
            item.querySelector('small').textContent = story.topic
            item.querySelector('a').href = story.url
            item.querySelector('a').textContent = story.title
            item.querySelector('p').textContent = story.intro
            item.querySelector('button').hidden = stories.length < 2
            feed.append(item)
        }
        more.hidden = !queue.length
        if (manual) feed.children[start]?.querySelector('a').focus()
    }

    function reorder(seed, restoring) {
        selected = seed
        focus.hidden = !seed
        focus.querySelector('span').textContent = seed ? 'More like “' + seed.title + '”' : ''
        const score = story => 2 * story.links.filter(key => seed.links.includes(key)).length + Number(story.topic === seed.topic)
        queue = stories.filter(story => story !== seed)
        if (seed) queue.sort((a, b) => score(b) - score(a))
        feed.replaceChildren()
        if (restoring) {
            const byUrl = new Map(queue.map(story => [story.url, story]))
            const visible = restoring.map(url => byUrl.get(url)).filter(Boolean)
            queue = [...visible, ...queue.filter(story => !visible.includes(story))]
            append(false, visible.length || 9)
            return
        }
        append(false)
        const target = seed ? focus : feed
        target.scrollIntoView({ block: 'start' })
        target.querySelector(seed ? 'button' : 'a')?.focus({ preventScroll: true })
    }

    feed.querySelectorAll('button').forEach(button => button.hidden = stories.length < 2)
    feed.addEventListener('click', event => {
        if (!event.target.matches('button')) return
        const url = event.target.closest('article').querySelector('a').getAttribute('href')
        reorder(stories.find(story => story.url === url))
    })
    focus.querySelector('button').onclick = () => reorder(null)
    more.hidden = !queue.length
    more.onclick = () => append(true)
    const saved = history.state?.journal
    if (saved && performance.getEntriesByType('navigation')[0]?.type === 'back_forward') reorder(stories.find(story => story.url === saved.seed), saved.visible)
    // Pause after two automatic batches so the footer stays reachable.
    if ('IntersectionObserver' in window) {
        new IntersectionObserver(([entry]) => {
            if (entry.isIntersecting && feed.childElementCount < 27 && queue.length) append(false)
        }).observe(more)
    }
}
