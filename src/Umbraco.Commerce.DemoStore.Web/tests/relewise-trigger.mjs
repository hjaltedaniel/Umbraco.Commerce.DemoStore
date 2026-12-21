import assert from 'node:assert/strict'
import { randomUUID } from 'node:crypto'
import { request } from 'playwright'

// Run against a local test visitor only. This adds one real interest to the local database.
const { STORE_URL, DATASET_ID, VISITOR_ID, CATEGORY_ID, ENGAGE_SECRET } = process.env
assert(STORE_URL && DATASET_ID && VISITOR_ID && CATEGORY_ID && ENGAGE_SECRET, 'Missing test configuration')
assert(['localhost', '127.0.0.1'].includes(new URL(STORE_URL).hostname))
const client = await request.newContext({ baseURL: STORE_URL, ignoreHTTPSErrors: true })
const delivery = {
    DatasetId: DATASET_ID,
    Id: randomUUID(),
    TypeName: 'ProductCategoryInterestTriggerConfiguration',
    IsFakeTrigger: true,
    Settings: { EngageSecret: ENGAGE_SECRET },
    Trigger: { User: { TemporaryIds: [VISITOR_ID] }, Categories: [{ LastPath: [CATEGORY_ID], Views: 3 }] }
}
async function post(changes, expected) {
    const response = await client.post('/api/relewise/triggers', {
        data: { ...delivery, ...changes }, maxRedirects: 0
    })
    assert.equal(response.status(), expected)
    if (expected === 200) return response.json()
}
try {
    await post({ Settings: {} }, 401)
    await post({ DatasetId: randomUUID() }, 403)
    await post({ Trigger: null }, 400)
    assert.deepEqual(await post({}, 200), { stored: 1, skipped: 0 })
    assert.deepEqual(await post({}, 200), { stored: 0, skipped: 1 })
    console.log('Category Interest delivery and duplicate suppression passed')
} finally {
    await client.dispose()
}
