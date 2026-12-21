# Brewing a better experience

*Building a personalized tea shop with Umbraco and Relewise.*

[Development plan](development-plan.md) · [Personal blog](https://hjaltedaniel.io/blog/) · [Blendid demo](https://umbraco.relewise.hjaltedaniel.io)

In November I argued that [rule-based and discovery-based personalization work well together](https://hjaltedaniel.io/blog/rule-based-and-discovery-based-personalization/). On December 11 I shared what happened when I swapped the search provider in Umbraco’s Commerce DemoStore. Now I want to put that first idea to the test.

**Can a tea shop figure out that I’m buying a gift, help me choose it, and stop treating me like a gift shopper once I’ve bought it?**

## The story to follow

I usually buy Earl Grey for myself. Today I’m looking for a present. I browse gift boxes, read about Japanese tea ceremonies and tell the tea finder I have €50 to spend on a beginner. I choose a matcha starter kit. In the basket, the shop suggests something to go with it. A week later, I’m back for my usual tea.

Follow that shopper through every post. Come back to the same question when the technology changes. What does the shop know, what is it guessing, and what should it forget?

Write for Umbraco developers and the people who decide what goes on a storefront. Show where the integration earns its keep and where a simple editorial choice would work just as well.

## The articles

### 1. I got a little carried away with a tea shop

*Why replace the search provider in a working store?*

Start with Friday’s “about 140 lines” hook. Revisit the original diff and explain what counted. Compare it with the work left after installing `Relewise.Integrations.Umbraco.Commerce`. Separate package defaults from store-specific mapping for products, variants, categories, brands and content.

**Show** an Earl Grey search from the first keystroke through filtering and sorting. Pair it with a short annotated excerpt from `Program.cs`. Explain when the built-in search would be enough.

### 2. What happens when someone buys a bag of tea?

*Follow a single variant from the product page to a completed order.*

Walk through anonymous identity, product views, basket changes, login and checkout. Explain how a variant ID and a price travel between Commerce and Relewise. What happens if I refresh the confirmation page?

**Show** a side-by-side recording of the shop and a redacted event timeline. Reconcile one order against the basket, including quantities, currency and totals.

### 3. I don’t want to deploy every time marketing wants a new recommendation

*Give an editor control over a placement.*

Start with the existing homepage Block List. Build “Something for a rainy afternoon” using a recommendation element with a heading, strategy, category, item count and fallback. Explain which choices belong to the editor and which products Relewise selects.

**Show** an editor publishing the same element on a homepage and a brewing guide. Include the empty-results case. Explore recommending the guide back to shoppers browsing matcha.

### 4. What if the shop already knows why I’m here?

*Connect Umbraco Engage profiles to Relewise.*

Give an everyday tea drinker and a gift shopper the same Earl Grey query. Trace how Engage recognizes intent, how the two systems identify the visitor and how a specific rule uses the signal. Distinguish segments, personas and journey steps. Explain when the signal becomes available and when it expires.

**Show** the two results side by side, then remove the gift signal. Include the case where a profile update alone changes nothing.

### 5. Sometimes, you could just ask

*Build a tea finder with Umbraco Forms.*

Ask who the tea is for, what flavours they like, whether caffeine matters and how much they want to spend. Use the answers immediately, record a successful submission as an Engage goal and explain which preferences are worth keeping.

**Show** a €50 beginner gift journey. What happens when I say I like green tea but keep buying Earl Grey? Distinguish a preference for this gift from a preference about me.

### 6. Can Relewise teach Umbraco Engage something in return?

*Investigate one signal travelling in the opposite direction.*

Try using category affinity to select an editorial guide in Engage. Establish what the APIs expose, what needs calculating and how often the result can change. Compare the effort with using Engage’s own page history.

**Show** one changed editorial experience and its expiry, or explain why the simpler approach won. Publish the finding even if the integration goes no further.

### 7. Are our recommendations actually helping?

*Test one merchandising decision in the basket.*

Keep the heading, layout, placement and product count identical. Let Engage assign a variation. Pass that variation to Relewise as request context and boost complementary accessories only for the treatment group.

**Show** the route from assignment through a rendered placement to checkout. Explain why seeing the right products in both variants proves the wiring works but says nothing about uplift.

### 8. What’s a better recommendation actually worth?

*Connect Engage goals to Commerce outcomes.*

Distinguish clicks, tea finder completions and basket additions from purchases. Reconcile a completed order with its value. Explain the difference between revenue associated with a recommendation and additional revenue caused by it.

**Show** the calculation for revenue per exposed visitor, including visitors who bought nothing. Label synthetic data and discuss what traffic would be needed before drawing conclusions.

### Optional retrospective. What I’d do differently on a real webshop

Look back at consent, identity, retention, caching, response times, outages, catalog freshness, conflicting rules, experiment maintenance and development effort. Name one thing worth reusing and one thing worth removing.

## Publishing checklist

Aim for 1,200–2,000 words per article, published every week or two as the work becomes reproducible. Each post should stand alone.

- [ ] Open with a shopper or editor problem and show the result early.
- [ ] Include a short recording or paired screenshots, a focused code example and a surprise or limitation.
- [ ] Identify the package versions, demo data, backoffice setup and any custom code required.
- [ ] Link to a tested Git tag for that stage, the live shop and the adjacent articles. Check the hosted shop still demonstrates the claim.
- [ ] Remove credentials and visitor identifiers from captures. Mark simulated behavior and illustrative numbers.
- [ ] Pull one concrete observation and a short clip into a LinkedIn follow-up.
