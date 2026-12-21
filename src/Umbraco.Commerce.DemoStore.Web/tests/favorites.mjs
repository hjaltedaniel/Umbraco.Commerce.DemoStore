import assert from 'node:assert/strict'
import { chromium } from 'playwright'

const browser = await chromium.launch()
try {
    for (const width of [390, 1440]) {
        const options = {
            baseURL: process.env.STORE_URL || 'https://localhost:44322',
            ignoreHTTPSErrors: true, viewport: { width, height: 900 }
        }
        const page = await browser.newPage(options)
        page.setDefaultTimeout(10000)
        const header = page.locator('.mast').getByRole('link', { name: 'Favorites', exact: true })
        const items = page.locator('[data-favorite-item]')
        const empty = page.locator('[data-favorites-empty]')
        const reaction = (value, pressed) => page.locator(
            `.engagement:not([aria-busy=true]) button[value="${value}"][aria-pressed="${pressed}"]:enabled`
        )
        async function checkLayout() {
            await page.evaluate(() => document.fonts.ready)
            assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
            assert(await header.evaluate(link => {
                const rect = link.getBoundingClientRect()
                return rect.width > 0 && rect.left >= 0 && rect.right <= innerWidth
            }))
        }

        await page.goto('/tea-journal/')
        await page.locator('.journal-feed h2 a').first().click()
        const tea = await page.locator('.journal-article .tea-link').first().getAttribute('href')
        const saved = []
        for (const url of [page.url(), tea]) {
            await page.goto(url)
            await checkLayout()
            const name = (await page.locator('.journal-article h1, .tea-order h1').innerText()).trim()
            saved.push({ name, path: new URL(page.url()).pathname })
            for (const value of ['Like', 'Favorite']) {
                await reaction(value, false).click()
                await reaction(value, true).waitFor()
            }
        }

        await header.click()
        await items.nth(1).waitFor()
        const collection = page.url()
        const guest = await browser.newPage(options)
        await guest.goto(collection)
        await guest.locator('[data-favorites-empty]').waitFor()
        assert.equal(await guest.locator('[data-favorite-item]').count(), 0)
        await guest.close()

        for (const [index, { name, path }] of saved.entries()) {
            await page.reload()
            await items.nth(saved.length - index - 1).waitFor()
            assert.equal(await items.count(), saved.length - index)
            assert.equal(await empty.isVisible(), false)
            await checkLayout()
            const remove = items.getByRole('button', { name: `Remove ${name} from favorites`, exact: true })
            await items.filter({ hasText: name }).locator('a').first().click()
            await page.waitForURL(url => url.pathname === path)
            await reaction('Favorite', true).waitFor()
            await header.click()
            await remove.click()
            await remove.waitFor({ state: 'detached' })
        }
        await empty.waitFor()
        await page.reload()
        await empty.waitFor()
        assert.equal(await items.count(), 0)
        await checkLayout()
        for (const { path } of saved) {
            await page.goto(path)
            await reaction('Like', true).waitFor()
            await reaction('Favorite', false).waitFor()
            await reaction('Like', true).click()
            await reaction('Like', false).waitFor()
        }
        await page.close()
        console.log('Favorites passed at', width)
    }
} finally {
    await browser.close()
}
