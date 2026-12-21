import assert from 'node:assert/strict'
import { chromium } from 'playwright'

const options = { baseURL: process.env.STORE_URL || 'https://localhost:44322', ignoreHTTPSErrors: true }
const article = '/tea-journal/tea-comparisons/assam-or-english-breakfast/'
let browser = await chromium.launch()
try {
    const page = await browser.newPage(options)
    await page.goto('/tea-journal/?list=read')
    assert.equal(await page.locator('.journal-feed a').count(), 0)
    await page.goto(article)
    const featured = await page.locator('.journal-article .tea-link').evaluateAll(links => links.map(a => a.pathname))
    const more = await page.locator('.tea-shelf .tea-link').evaluateAll(links => links.map(a => a.pathname))
    assert(more.length && more.every(path => !featured.includes(path)))
    await page.goto('/products/jing-tea/darjeeling-2nd-flush-teabags/')
    const cookies = (await page.context().cookies()).filter(c => c.expires > Date.now() / 1000)
    await browser.close()

    browser = await chromium.launch()
    const returning = await browser.newPage({ ...options, storageState: { cookies, origins: [] } })
    await returning.goto('/tea-journal/?list=read')
    assert.equal(await returning.locator('.journal-feed a').first().getAttribute('href'), article)
    await returning.click('#journal-lists a:has-text("For you")')
    const titles = await returning.locator('.journal-feed a').allTextContents()
    assert(titles.some(title => title.includes('Darjeeling')))
    assert(titles.some(title => /Assam|English Breakfast/.test(title)))
    assert(!titles.includes('Assam or English Breakfast'))
    await returning.goto('/tea-journal/tea-recipes/?list=popular')
    const topics = await returning.locator('.journal-feed small').allTextContents()
    assert(topics.length && topics.every(t => t === 'Tea recipes'))
    console.log('Relewise journal history, product suggestions and topic popularity passed')
} finally {
    await browser.close()
}
