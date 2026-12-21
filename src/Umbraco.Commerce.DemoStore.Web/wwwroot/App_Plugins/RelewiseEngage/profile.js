import { UmbLitElement } from '@umbraco-cms/backoffice/lit-element'
import { UMB_ENTITY_WORKSPACE_CONTEXT } from '@umbraco-cms/backoffice/workspace'
import { css, html } from '@umbraco-cms/backoffice/external/lit'
import { read } from './api.js'

export default class RelewiseInterests extends UmbLitElement {
    static properties = { interests: { state: true } }
    static styles = css`
        table { width: 100%; text-align: left; border-collapse: collapse }
        td, th { padding: 8px; border-bottom: 1px solid var(--uui-color-border) }
    `

    constructor() {
        super()
        this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, context => {
            this.observe(context?.unique, id => this.load(id), 'visitor')
        })
    }

    async load(id) {
        this.visitor = id
        this.interests = undefined
        if (!id) return
        const data = await read('profiles/' + encodeURIComponent(id)).catch(() => null)
        if (id === this.visitor) this.interests = data
    }

    render() {
        return html`<h3>Relewise · Category Interest</h3>${this.renderInterests()}`
    }

    renderInterests() {
        if (this.interests === undefined) return 'Loading…'
        if (!this.interests) return 'Unable to load interests for this profile.'
        if (!this.interests.length) return 'No category interests received in the last 90 days.'
        return html`<table>
            <thead><tr><th>Category</th><th>Triggers in 90 days</th><th>Latest views</th>
                <th>First received</th><th>Last received</th></tr></thead>
            <tbody>${this.interests.map(item => html`<tr>
                <td>${item.category}</td><td>${item.occurrences}</td><td>${item.views}</td>
                <td>${new Date(item.first).toLocaleString()}</td>
                <td>${new Date(item.latest).toLocaleString()}</td>
            </tr>`)}</tbody>
        </table>`
    }
}
customElements.define('relewise-interests', RelewiseInterests)
