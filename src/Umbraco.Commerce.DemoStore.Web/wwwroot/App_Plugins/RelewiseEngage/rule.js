import { UeSegmentRuleBaseElement } from '@umbraco-engage/backoffice/segment-rules'
import { css, html } from '@umbraco-cms/backoffice/external/lit'
import { read } from './api.js'

export default class RelewiseCategoryInterest extends UeSegmentRuleBaseElement {
    static properties = { categories: { state: true }, search: { state: true } }
    static styles = [UeSegmentRuleBaseElement.styles, css`
        label { display: block; margin: 8px 0 }
        input { padding: 6px }
        input[type=number] { width: 5em }
        .choices { max-height: 220px; overflow: auto }
    `]

    async connectedCallback() {
        super.connectedCallback()
        this.search = ''
        this.categories = await read('categories').catch(() => null)
    }

    renderReadOnly() {
        const config = this.value?.config
        if (!config) return
        const names = config.CategoryIds.map(id => this.categories?.[id] ?? id)
        return html`Relewise · Category Interest in ${names.join(' or ')}
            (at least ${config.MinimumOccurrences} in ${config.Days} days)`
    }

    renderEditor() {
        if (this.categories === undefined) return 'Loading categories…'
        if (!this.categories) return 'Unable to load categories.'
        const config = (this.pending ?? this.value).config
        const selected = config.CategoryIds
        const matches = Object.entries(this.categories).filter(([, name]) =>
            name.toLowerCase().includes(this.search.toLowerCase()))
        return html`
            <p>Match when any one selected category reaches the minimum. Each trigger counts once, regardless of views.</p>
            <input type="search" placeholder="Find a category" @input=${e => this.search = e.target.value}>
            <div class="choices">${matches.map(([id, name]) => html`
                <label><input type="checkbox" .checked=${selected.includes(id)}
                    @change=${e => this.updateParameterValue(e.target.checked
                        ? [...selected, id] : selected.filter(key => key !== id), 'CategoryIds')}>
                    ${name}</label>`)}</div>
            ${selected.length ? '' : html`<p>Select at least one category.</p>`}
            <label>Minimum triggers <input type="number" min="1" max="2147483647" .value=${config.MinimumOccurrences}
                @change=${e => this.setNumber(e.target, 'MinimumOccurrences')}></label>
            <label>Within the last <input type="number" min="1" max="90" .value=${config.Days}
                @change=${e => this.setNumber(e.target, 'Days')}> days</label>`
    }

    setNumber(input, key) {
        if (!input.value || !input.validity.valid) input.value = (this.pending ?? this.value).config[key]
        else this.updateParameterValue(input.valueAsNumber, key)
    }

}
customElements.define('relewise-category-interest', RelewiseCategoryInterest)
