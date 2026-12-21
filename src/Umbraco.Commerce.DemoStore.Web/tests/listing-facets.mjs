import assert from 'node:assert/strict'
import { chromium } from 'playwright'

// Home: Brand (2), Category (2), Tasting notes (2), Price ranges (5, 12.50, 25).
// Black Tea: Price slider (50), Brand (2). Nemi: Category (1). Green Tea: inherit.
const baseURL = process.env.STORE_URL || 'https://localhost:44322'
const browser = await chromium.launch()
try {
    for (const width of [1440, 390]) {
        const page = await browser.newPage({ baseURL, ignoreHTTPSErrors: true, viewport: { width, height: 900 } })
        page.setDefaultTimeout(12000)
        const visit = async path => {
            await page.goto(path, { waitUntil: 'domcontentloaded' })
            await page.waitForSelector('[data-listing-enhanced]')
            if (width < 1024) await page.click('#catalog-filter-toggle')
        }
        const legends = () => page.locator('#catalog-filters legend').allTextContents()
        await visit('/categories/black-tea/')
        assert.deepEqual(await legends(), ['Price', 'Brand'])
        const brands = page.locator('input[name=brand]:visible')
        assert.equal(await brands.count(), 2)
        await page.click('#more-brand')
        assert(await brands.count() > 2)
        await brands.nth(2).check()
        await page.waitForURL(/brand=/)
        await page.click('#more-brand')
        assert(await page.locator('input[name=brand]:checked').isVisible())
        await page.click('#catalog-clear')
        await page.waitForURL('**/black-tea/')
        await page.locator('#catalog-maxPrice').fill('10')
        await page.waitForURL(/maxPrice=10/)
        await page.locator('#catalog-minPrice').fill('6')
        await page.waitForURL(/minPrice=6/)
        assert.match(await page.getAttribute('.catalog-pages a[rel=next]', 'href'), /minPrice=6&maxPrice=10/)
        await page.click('#catalog-clear')
        await page.waitForURL('**/black-tea/')
        await page.goBack()
        await page.waitForSelector('#catalog-minPrice[value="6"]')
        await visit('/categories/green-tea/')
        assert.deepEqual(await legends(), ['Brand', 'Tasting Notes', 'Price'])
        const band = page.locator('input[value="5-12.5"]')
        const count = await band.locator('..').locator('.catalog-option-count').innerText()
        await band.check()
        await page.waitForURL(/price=5-12.5/)
        assert.equal(await page.innerText('#catalog-result-count'), count + ' products')
        await visit('/products/nemi/?price=under-10&tastingNotes=Floral')
        assert.deepEqual(await legends(), ['Category'])
        assert.equal(await page.locator('#catalog-clear').count(), 0)
        await page.close()
    }
} finally {
    await browser.close()
}
