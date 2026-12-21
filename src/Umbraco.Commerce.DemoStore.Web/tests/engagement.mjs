import assert from 'node:assert/strict'
import { chromium } from 'playwright'

const browser = await chromium.launch()
try {
    for (const width of [390, 1440]) {
        const page = await browser.newPage({
            baseURL: process.env.STORE_URL || 'https://localhost:44322',
            ignoreHTTPSErrors: true, viewport: { width, height: 900 }
        })
        page.setDefaultTimeout(5000)
        const group = page.locator('.engagement')
        const click = value => group.locator('button[value="' + value + '"]').click()
        async function check(...expected) {
            await page.locator('.engagement:not([aria-busy=true]) button:enabled').first().waitFor()
            assert.deepEqual(await group.locator('[aria-pressed=true]').evaluateAll(items => items.map(b => b.value)), expected)
            assert.equal(await group.locator('[role=status]').textContent(), '')
            assert(await group.evaluate(e => e.getBoundingClientRect().right <= innerWidth))
        }

        await page.goto('/tea-journal/')
        await page.locator('.journal-feed h2 a').first().click()
        const story = page.url()
        const tea = await page.locator('.journal-article .tea-link').first().getAttribute('href')
        for (const url of [story, tea]) {
            await page.goto(url)
            await check()
            await click('Like')
            await check('Like')
            await click('Favorite')
            await check('Like', 'Favorite')
            await click('Dislike')
            await check('Dislike', 'Favorite')
            await page.reload()
            await check('Dislike', 'Favorite')
            await click('Dislike')
            await check('Favorite')
            await click('Favorite')
            await check()
            await click('Like')
            await check('Like')
        }
        await page.goto(story)
        await check('Like')
        await click('Like')
        await check()
        await page.goto(tea)
        await check('Like')
        await click('Like')
        await check()
        if (await group.getAttribute('data-storage') === 'relewise') {
            await page.route('**/shop/engagement/*', route => route.fulfill({ status: 503 }))
            const favorite = group.locator('button[value=Favorite]')
            await favorite.press('Space')
            await group.getByText('Could not save', { exact: false }).waitFor()
            assert.equal(await favorite.getAttribute('aria-pressed'), 'false')
            assert(await favorite.evaluate(button => button === document.activeElement))
        }
        await page.close()
        console.log('Engagement passed at', width)
    }
} finally {
    await browser.close()
}
