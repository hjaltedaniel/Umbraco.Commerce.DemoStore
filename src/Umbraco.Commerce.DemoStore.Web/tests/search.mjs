import assert from 'node:assert/strict'
import { chromium } from 'playwright'

const browser = await chromium.launch()
try {
    const page = await browser.newPage({
        baseURL: process.env.STORE_URL || 'https://localhost:44322',
        ignoreHTTPSErrors: true
    })
    page.setDefaultTimeout(10000)
    await page.goto('/')
    await page.keyboard.press('Control+k')
    const dialog = page.locator('#live-search')
    const input = dialog.locator('input')
    const ready = dialog.locator('.live-results[aria-busy=false]')
    const pack = ready.locator('.tea-link[href*="/nemi/earl-grey/"]')
    await input.fill('earl gr')
    await pack.waitFor()
    assert.match(await pack.getAttribute('href'), /\?pack=/)
    assert.equal(await dialog.locator('.live-completion').textContent(), 'ey')
    await input.press('Tab')
    assert.match(await input.inputValue(), /^earl grey$/i)
    await dialog.locator('.live-return').click()
    await pack.waitFor()

    // Move past the last suggestion before its products arrive.
    const terms = await ready.locator('[data-term]').all()
    const last = await terms.at(-1).getAttribute('data-term')
    assert.notEqual(last, 'earl grey')
    await page.route('**/search/?*preview=1', async route => {
        await new Promise(resolve => setTimeout(resolve, 300))
        await route.continue()
    })
    for (let i = 0; i <= terms.length; i++) await page.keyboard.press('ArrowDown')
    await ready.locator('.tea-link:focus').waitFor()
    assert.equal(await ready.locator('.live-matches').getAttribute('data-query'), last)
    assert.equal(await input.inputValue(), 'earl gr')
    const href = await ready.locator('.tea-link:focus').getAttribute('href')
    await page.keyboard.press('Enter')
    await page.waitForURL(new URL(href, page.url()).href)
    await page.goBack()
    await dialog.locator('.live-return').click()
    await pack.waitFor()

    // An obsolete preview must never overwrite a newer query.
    const delayed = page.waitForRequest('**/search/?*preview=1')
    await dialog.locator('[data-term]').last().focus()
    await delayed
    await input.fill('crumpets')
    await ready.locator('.journal-result').first().waitFor()
    await page.waitForTimeout(400)
    assert.match(await ready.innerText(), /no products for.*crumpets/i)
    await page.route('**/search/?q=gift', route => route.fulfill({ status: 503 }), { times: 1 })
    await input.fill('gift')
    await ready.getByText(/Preview unavailable/).waitFor()
    await input.press('Enter')
    await page.waitForURL(/search\/\?q=gift/)
    console.log('Search completion, rapid navigation, Back, recovery and fallback passed')
} finally {
    await browser.close()
}
