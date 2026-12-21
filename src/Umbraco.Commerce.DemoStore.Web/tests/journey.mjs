import assert from 'node:assert/strict'
import { chromium } from 'playwright'

const baseURL = process.env.STORE_URL || 'https://localhost:44322'
const browser = await chromium.launch()

try {
    for (const mobile of [false, true]) {
        const page = await browser.newPage({
            baseURL, ignoreHTTPSErrors: true,
            viewport: mobile ? { width: 390, height: 844 } : { width: 1440, height: 900 },
            hasTouch: mobile, reducedMotion: mobile ? 'reduce' : 'no-preference'
        })
        page.setDefaultTimeout(10000)
        const errors = []
        page.on('pageerror', error => errors.push(error.message))
        await page.goto('/tea-journal/')
        if (mobile) {
            await page.setViewportSize({ width: 320, height: 740 })
            assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
            await page.locator('#journal-topics a').last().waitFor()
            await page.fill('.journal-search input', 'lavender honey latte')
            await page.click('.journal-search button')
            await page.waitForURL(/story=/)
            assert.match(await page.locator('.journal-feed h2').first().innerText(), /lavender honey latte/i)
            await page.click('.journal-query a')
            await page.waitForURL(url => !url.searchParams.has('story'))
            await page.setViewportSize({ width: 390, height: 844 })
        }
        await page.locator('.journal-feed button').first().click()
        const focus = page.locator('.journal-focus')
        const seed = await focus.innerText()
        assert((await focus.boundingBox()).y >= 0)
        const story = page.locator('.journal-feed h2 a').first()
        const name = await story.innerText()
        await story.click()
        await page.locator('.journal-article').waitFor()
        await page.goBack()
        await focus.waitFor()
        assert.equal(await focus.innerText(), seed)
        assert.equal(await story.innerText(), name)
        await page.goto('/products/bird-blend-tea-co/butter-toffee-popcorn-tea/')
        const pouch = page.locator('.tea-option').filter({ hasText: '50g pouch · 25 cups' })
        assert.match(await pouch.innerText(), /£17\.00\/100g/)

        await page.goto('/')
        await page.locator('#flight .cups .citrus').click()
        assert.match(await page.innerText('#flight .pick:visible'), /Fruity & Citrus/i)
        assert.equal(await page.locator('#flight .flight-unit:visible').count(), 0)
        await page.click('#flight .compare')
        await page.locator('#flight .flight-unit:visible').first().waitFor()
        assert.equal(await page.locator('#flight .pick:visible').count(), await page.locator('#flight .cups a').count())
        await page.locator('#flight .pick:visible .pack').first().click()
        await page.waitForURL(/pack=/)
        await page.goBack()
        await page.locator('#flight .compare[aria-expanded=true]').waitFor({ timeout: 3000 })
        assert.equal(await page.locator('#flight .cups .citrus').getAttribute('aria-pressed'), 'true')
        assert.match(await page.locator('#flight .pick:visible').first().innerText(), /Fruity & Citrus/i)
        assert.equal(await page.locator('#flight .pick:visible').count(), await page.locator('#flight .cups a').count())
        await page.click('#flight .comparison button')
        assert.equal(await page.locator('#flight .flight-unit:visible').count(), 0)

        await page.click(mobile ? '.phone-search' : '.quick-search input')
        const dialog = page.locator('#live-search')
        const ready = dialog.locator('.live-results[aria-busy=false]')
        const input = dialog.locator('input')
        await input.fill('earl gr')
        const suggestion = ready.getByRole('button', { name: /^earl grey$/i })
        await suggestion.waitFor()
        assert.equal(await ready.locator('.live-terms h2').innerText(), 'Suggested searches')
        await ready.locator('.tea-link').filter({ hasText: /Nemi/i }).waitFor()
        assert.equal(await input.inputValue(), 'earl gr')
        assert.equal(await dialog.locator('.live-completion').innerText(), 'ey')
        if (mobile) await suggestion.tap()
        else {
            await input.press('ArrowDown')
            await page.keyboard.press('Enter')
        }
        if (mobile) {
            await ready.locator('.journal-result').first().click()
            await page.locator('.journal-article').waitFor()
            await page.goBack()
            await ready.locator('.tea-link').first().waitFor()
            assert.match(await input.inputValue(), /^earl grey$/i)
        }
        const nemi = ready.locator('.tea-link').filter({ hasText: /Nemi/i })
        await nemi.click()
        await page.waitForURL(/products\/nemi\/earl-grey/)
        const pack = page.locator('.tea-option').filter({ hasText: '30 tea bags' })
        const price = await pack.locator('strong').innerText()
        await pack.click()
        assert(new URL(page.url()).searchParams.has('pack'))
        await page.reload()
        assert(await pack.locator('input').isChecked())
        assert.equal(await page.innerText('.gallery-pack'), '30 tea bags')
        assert((await page.innerText('#add-to-cart')).includes(price))
        const before = page.url()
        if (mobile) await page.route('**/cart/?powerstep=*', route => route.fulfill({ status: 503 }))
        await page.click('#add-to-cart')
        await page.waitForSelector('.bag-drawer[open]')
        assert.match(await page.innerText('.bag-product'), /30 tea bags/)
        assert.equal(await page.innerText('.bag-total strong'), price)
        assert.equal(page.url(), before)
        let total = price
        if (mobile) {
            assert.equal(await page.locator('.bag-pairings').isVisible(), false)
        } else {
            const offers = page.locator('.bag-offer a')
            await offers.first().waitFor()
            const inBasket = new Set([new URL(before).pathname])
            const paths = () => offers.evaluateAll(links => links.map(link => link.pathname))
            const initial = await paths()
            assert(initial.every(path => !inBasket.has(path)))
            inBasket.add(initial[0])
            const extra = (await offers.first().innerText()).match(/£[\d.]+/)[0]
            total = '£' + (Number(price.slice(1)) + Number(extra.slice(1))).toFixed(2)
            await page.locator('.bag-offer button').first().click()
            await page.locator('.bag-total strong').getByText(total).waitFor()
            await offers.first().waitFor()
            assert((await paths()).every(path => !inBasket.has(path)))
            assert.equal(page.url(), before)
        }
        await page.click('.bag-continue')
        assert.equal(await page.innerText('.basket-count'), mobile ? '1' : '2')
        await page.click('.mast-basket')
        assert.equal(await page.innerText('#basket-subtotal'), total)
        assert.deepEqual(errors, [])
        console.log(mobile ? 'Mobile with reduced motion' : 'Desktop', 'passed', total)
        await page.close()
    }
    const plain = await browser.newPage({ baseURL, ignoreHTTPSErrors: true, javaScriptEnabled: false })
    await plain.goto('/')
    assert(await plain.locator('#flight .pick-tea').first().isVisible())
    await plain.locator('#flight .pick-tea').first().click()
    assert(await plain.locator('.tea-order form #add-to-cart').isVisible())
    console.log('Razor fallback passed')
} finally {
    await browser.close()
}
