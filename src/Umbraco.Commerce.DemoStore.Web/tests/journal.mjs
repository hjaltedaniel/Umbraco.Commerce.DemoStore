import assert from 'node:assert/strict'
import { chromium } from 'playwright'

const browser = await chromium.launch()
try {
    for (const width of [1440, 390]) {
        const page = await browser.newPage({
            baseURL: process.env.STORE_URL || 'https://localhost:44322',
            ignoreHTTPSErrors: true, viewport: { width, height: 900 }
        })
        page.setDefaultTimeout(15000)
        const errors = []
        page.on('pageerror', e => errors.push(e.message))
        await page.goto('/tea-journal/')
        const stories = await page.locator('#journal-data').evaluate(e => JSON.parse(e.textContent))
        const cards = page.locator('.journal-feed article')
        const urls = () => cards.locator('a').evaluateAll(links => links.map(a => a.getAttribute('href')))
        assert.equal(await cards.count(), 9)
        assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
        await cards.first().locator('button').click()
        const first = (await urls())[0]
        const next = stories.find(s => s.url === first)
        assert(next.links.some(key => stories[0].links.includes(key)))
        assert(!(await urls()).includes(stories[0].url))
        await page.click('.journal-focus button')
        assert.deepEqual(await urls(), stories.slice(0, 9).map(s => s.url))
        await page.locator('.journal-more').scrollIntoViewIfNeeded()
        await cards.nth(9).waitFor()
        assert.equal(new Set(await urls()).size, await cards.count())
        await page.locator('#journal-topics a[href*="/tea-recipes/"]').click()
        await page.waitForURL('**/tea-recipes/')
        assert((await cards.locator('small').allTextContents()).every(t => t === 'Tea recipes'))
        await page.click(width === 390 ? '.phone-search' : '.quick-search input')
        await page.fill('#live-search input', 'Earl Grey')
        await page.locator('#live-search .tea-link').first().waitFor()
        assert.equal(await page.locator('#live-search [data-term="earl grey" i]').count(), 0)
        await page.locator('#live-search .journal-result').first().waitFor()
        await page.press('#live-search input', 'Enter')
        await page.waitForURL('**/search/?q=*')
        await page.locator('#catalog-listing .journal-result').filter({ hasText: /Earl Grey/i }).first().click()
        await page.locator('.journal-article .tea-link').first().click()
        await page.locator('.tea-detail').waitFor()
        assert(await page.locator('.journal-result').count() > 0)
        assert.deepEqual(errors, [])
        await page.close()
        console.log('Journal passed at', width)
    }
    const plain = await browser.newPage({
        baseURL: process.env.STORE_URL || 'https://localhost:44322',
        ignoreHTTPSErrors: true, javaScriptEnabled: false
    })
    await plain.goto('/tea-journal/tea-recipes/')
    assert(await plain.locator('.rte a').count() > 9)
    console.log('Journal archive passed without JavaScript')
} finally {
    await browser.close()
}
