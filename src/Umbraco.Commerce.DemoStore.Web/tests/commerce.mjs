import assert from 'node:assert/strict'
import { chromium } from 'playwright'

const baseURL = process.env.STORE_URL || 'https://localhost:44322'
const browser = await chromium.launch()
try {
    for (const mobile of [false, true]) {
        const page = await browser.newPage({
            baseURL, ignoreHTTPSErrors: true,
            viewport: mobile ? { width: 390, height: 844 } : { width: 1440, height: 900 }
        })
        page.setDefaultTimeout(12000)
        const errors = []
        page.on('pageerror', error => errors.push(error.message))
        await page.goto('/search/?q=lavender+honey+latte')
        const story = page.locator('#catalog-listing .journal-result').first()
        const product = page.locator('#catalog-results .tea-price').first()
        const top = async locator => (await locator.boundingBox()).y
        assert(await top(story) < await top(product))
        await page.goto('/search/?q=crumpets')
        assert.match(await page.innerText('.catalog-message'), /story found/i)
        assert.doesNotMatch(await page.innerText('.catalog-message'), /spelling/i)
        await page.goto('/search/?q=Earl+Grey')
        assert(await top(product) < await top(story))
        if (mobile) await page.click('#catalog-filter-toggle')
        await page.check('#catalog-format-loose-leaf')
        await page.waitForURL(/format=loose-leaf/)
        if (mobile) {
            await page.click('.show-results')
            assert(await top(page.locator('.catalog-applied')) >= 0)
        }
        const tea = page.locator('.catalog-results a[href*="/nemi/earl-grey/"]')
        assert.match(await tea.innerText(), /125g/)
        await page.selectOption('#catalog-sort', 'price-asc')
        await page.waitForURL(/sort=price-asc/)
        const prices = async () => (await page.locator('.catalog-results .tea-price').allInnerTexts())
            .map(label => Number(label.match(/£([\d.]+)/)[1]))
        const firstPage = await prices()
        await page.click('.catalog-pages a[rel=next]')
        await page.waitForURL(/[?&]p=2/)
        const sorted = [...firstPage, ...await prices()]
        assert.deepEqual(sorted, [...sorted].sort((a, b) => a - b))
        await page.goBack()
        await page.locator('.catalog-pages a[rel=prev]').waitFor({ state: 'detached' })
        await page.click('.catalog-applied button')
        await page.waitForURL(url => !url.searchParams.has('format'))
        assert.equal(await page.inputValue('#catalog-sort'), 'price-asc')

        await page.goto('/products/nemi/earl-grey/')
        await page.locator('.tea-option').nth(1).click()
        await page.click('#add-to-cart')
        await page.click('.bag-view')
        const quantity = page.locator('.basket-quantity button')
        // A saved basket must submit on the first click without a preceding quantity edit.
        await page.click('.cart-options summary')
        const loosePack = page.locator('.cart-options button').filter({ hasText: '125g' })
        assert.deepEqual(await page.locator('.cart-options legend').allInnerTexts(), ['Tea bags', 'Loose leaf'])
        assert.match(await loosePack.innerText(), /£4[.]76\/100g/)
        assert.match(await page.innerText('.cart-pack'), /£0[.]28\/bag/)
        await loosePack.click()
        await page.locator('#basket-subtotal').getByText('£5.95').waitFor({ timeout: 4000 })
        assert.match(await page.innerText('.cart-pack'), /125g/)
        await page.click('.basket-undo button')
        await page.locator('#basket-subtotal').getByText('£8.49').waitFor()
        assert.match(await page.innerText('.cart-pack'), /30 tea bags/)

        await page.click('.cart-options summary')
        await quantity.last().click()
        await page.locator('.cart-options button').filter({ hasText: '15 tea bags' }).click()
        await page.locator('#basket-subtotal').getByText('£9.90').waitFor()
        assert.equal(await page.inputValue('.basket-quantity input'), '2')
        assert.match(await page.innerText('.cart-pack'), /15 tea bags/)
        await page.click('.basket-undo button')
        await page.locator('#basket-subtotal').getByText('£16.98').waitFor()
        assert.match(await page.innerText('.cart-pack'), /30 tea bags/)
        assert.equal(await page.inputValue('.basket-quantity input'), '2')
        await page.click('.cart-remove')
        await page.locator('.basket-empty').waitFor()
        await page.click('.basket-undo button')
        assert.equal(await page.innerText('#basket-subtotal'), '£16.98')
        await quantity.first().click()
        await page.click('.pay-link')
        await page.waitForURL(/customer-information/)
        if (!mobile) {
            const columns = page.locator('.checkout-layout > main, #order-summary')
            const widths = () => columns.evaluateAll(nodes => nodes.map(node => node.clientWidth))
            const desktop = await widths()
            assert.equal(desktop.length, 2)
            for (const width of [2007, 2560]) {
                await page.setViewportSize({ width, height: 1129 })
                const wide = await widths()
                assert.ok(wide.every((size, i) => size >= desktop[i]), 'Checkout columns shrank at ' + width)
            }
            await page.setViewportSize({ width: 1440, height: 900 })
        }
        if (mobile) await page.click('#order-summary-toggle')
        assert.match(await page.innerText('#order-summary'), /£8\.49/)
        await page.click('main button[type=submit]')
        await page.locator('.address-error').getByText('Enter your email.').waitFor()
        const shared = page.locator('[name=shippingSameAsBilling][type=checkbox]')
        await shared.uncheck()
        await page.locator('#shipping-info input:required').first().waitFor()
        await shared.check()
        assert.equal(await page.locator('#shipping-info input:required').count(), 0)
        for (const [field, value] of Object.entries({
            email: 'tea.demo@example.com',
            'billingAddress.Firstname': 'Avery', 'billingAddress.Lastname': 'Lane',
            'billingAddress.Line1': '12 Example Street', 'billingAddress.City': 'London',
            'billingAddress.ZipCode': 'SW1A 1AA'
        })) await page.locator('[name="' + field + '"]').fill(value)
        await page.click('#order-summary summary')
        await page.fill('#discount-code', 'BLENDID-NOT-A-CODE')
        await page.press('#discount-code', 'Enter')
        await page.locator('.field-validation-error').waitFor()
        assert.equal(await page.inputValue('[name=email]'), 'tea.demo@example.com')
        assert.equal(await page.inputValue('[name="billingAddress.ZipCode"]'), 'SW1A 1AA')
        await page.click('main button[type=submit]')
        const pickup = page.locator('label').filter({ has: page.locator('[data-method^="Pickup"]') })
        assert.match(await pickup.innerText(), /Sheffield/)
        const estimate = pickup.locator('small').filter({ hasText: 'Estimated total' })
        assert((await estimate.boundingBox()).height < 40, 'Delivery estimate should be readable on one line')
        await page.locator('[data-method^="Royal Mail"]').check()
        const amount = page.locator('[data-checkout-amount]:visible').first()
        assert.equal(await amount.innerText(), '£10.99')
        await page.getByRole('button', { name: 'Review order' }).click()
        await page.waitForURL(/review-order/)
        assert.equal(await amount.innerText(), '£10.99')
        assert.match(await page.innerText('#order-summary'), /Invoice fee/)
        assert.match(await page.innerText('main'), /Demo invoice · No payment due/)
        if (mobile) assert.match(await page.innerText('#order-summary-toggle'), /30 tea bags/)
        assert.equal(await page.isChecked('#acceptTerms'), false)
        assert.equal(await page.isDisabled('#continue'), true)
        assert.deepEqual(errors, [])
        console.log(mobile ? 'Mobile' : 'Desktop', 'passed through review. No order submitted.')
        await page.close()
    }
} finally {
    await browser.close()
}
