# Brewing a better experience

*Building a personalized tea shop with Umbraco and Relewise.*

[Development plan](development-plan.md) · [Personal blog](https://hjaltedaniel.io/blog/) · [Blendid demo](https://blendid.relewise.hjaltedaniel.io)

In November I argued that [rule-based and discovery-based personalization work well together](https://hjaltedaniel.io/blog/rule-based-and-discovery-based-personalization/). On December 11 I shared what happened when I swapped the search provider in Umbraco’s Commerce DemoStore. Now I want to put that idea to the test.

**Can a tea shop figure out that I’m buying a gift, help me choose it, and stop treating me like a gift shopper once I’ve bought it?**

I usually buy Earl Grey for myself. Today I’m browsing gift boxes, reading about Japanese tea ceremonies and looking for a beginner’s present under £50. I choose a matcha starter kit. In the basket, the shop suggests something to go with it. A week later, I’m back for my usual tea.

Follow that shopper through the series. What does the shop know, what is it guessing, and what should it forget?

## Writing order

| Articles | Where we are | Next step |
| --- | --- | --- |
| 1–3 | Ready to draft from the local storefront | Capture the examples and check readers can reproduce them before publishing. |
| 4–5 | Checkout and editor features partly demonstrated | Trace a completed purchase and publish a placement on a second page. |
| 6–7 | Both directions of the Engage integration exist | Show a change a shopper can see in each direction. |
| 8 | Feedback, favorites and a Forms email workflow exist | Build the tea finder and verify its conversion goal. |
| 9–10 | Experiment and attribution still to build | Test one basket change and reconcile outcomes. |
| 11 | Retrospective | Keep notes on effort, tradeoffs and surprises throughout. |

## The articles

### 1. I got a little carried away with a tea shop

*What did it take to get the first search working?*

Revisit Friday’s “about 140 lines” hook against the original diff. Explain what counted then and what the Commerce package simplifies now. Follow one product and its variants from Umbraco through catalog export to the first result. Distinguish Core, Commerce and Search from Blendid’s own brand, image and tasting-note mapping.

**Show** the original store, a short annotated excerpt from `Program.cs` and the same query after the swap. Explain when the built-in search would be enough.

### 2. What should a search for Earl Grey actually return?

*Take one query through the awkward cases.*

Start with an empty search, type `earl gr`, choose a prediction, compare packs and filter for loose leaf. What happens when yesterday’s £50 minimum leaves no matches today?

**Show** the difference between Relewise predictions and catalog suggestions, then try `earlgray` and `moonmist`. Explain when Blendid retries a corrected term, when it offers personal picks and why the original zero count stays visible.

### 3. What do crumpets have to do with selling tea?

*Explore where editorial content belongs in a shop.*

Compare `Earl Grey` (products), `lavender honey latte` (a recipe) and `crumpets` (a story linking to Assam). Follow the reader from the Tea Journal to a pack of tea and back.

**Show** three results pages side by side. Explain how Relewise ranks content, how Blendid chooses the layout and how “More like this” reorders the current feed locally. Give the editor’s product links some credit.

### 4. What happens when someone buys a bag of tea?

*Follow a single variant all the way to a completed order.*

Track an anonymous shopper through pack selection, basket changes, add-to-basket suggestions, login and payment. Compare the Commerce order, the Engage visitor’s order history and the Relewise purchase.

**Show** a redacted timeline with variant, quantity, currency, fees and totals. Refresh confirmation and explain what prevents a second purchase. Include an abandoned basket for comparison.

### 5. Letting an editor build a personalized tasting flight

*Which choices should an editor make, and which belong to the recommendation engine?*

Start with an editor arranging flavors in the homepage Block List. Follow one cup through the recommendation request, eligibility checks, duplicate prevention and fallback tea. Explain what varies per visitor and what stays fixed.

**Show** a flavor reorder, a sparse result and two packs being compared. Then publish a related recommendation block on a brewing guide without a deployment. Distinguish the tasting flight from the general-purpose placement.

### 6. What if the webshop already knows why I’m here?

*Use Engage to influence Relewise.*

Give an Everyday Drinker, a Gift Shopper and a Tea Explorer the same Earl Grey query. Trace visitor identity, persona scoring, journey stages and the active segment classification used by one merchandising rule.

**Show** the same shopper with the rule off and on. Then remove gift intent and repeat the query. Explain when the update takes effect and how it differs from individual browsing history.

### 7. Can Relewise teach Umbraco Engage something in return?

*Follow a Category Interest trigger back to an editorial decision.*

A visitor keeps exploring herbal teas. Follow the [trigger](relewise-triggers.md) through visitor matching, the category rule and Engage segment membership. Compare the effort with using Engage page history alone.

**Show** a changed hero or brewing guide, the delay before it appears and what happens when the interest expires. Explain why a trigger receipt alone doesn’t prove the visitor saw different content.

### 8. Sometimes, you could just ask

*Compare observed behavior, explicit feedback and declared preferences.*

I browse green tea, favorite matcha and ask for a caffeine-free gift. Which signal should win today? Start with likes, dislikes and favorites. Use the existing Forms email workflow to explain why providing a reply address doesn’t sign someone in.

**Show** the tea finder returning relevant options under £50, one successful submission goal and a return visit without the gift constraint. Explain which answers were kept and why.

### 9. Are our recommendations actually helping?

*Test one merchandising decision in the basket.*

Keep the heading, strategy, layout and product count identical. Let Engage assign a variation. Pass it to Relewise as request context and boost complementary accessories only for the treatment group.

**Show** assignment, the outgoing request, actual exposure and checkout. Explain how an empty placement affects measurement and why a functional demo cannot establish uplift.

### 10. What’s a better recommendation actually worth?

*Connect Engage goals to Commerce outcomes.*

Distinguish clicks, tea finder completions and basket additions from purchases. Reconcile one order with its value. Explain the difference between revenue associated with a recommendation and additional revenue caused by it.

**Show** revenue per visitor in each group, including non-buyers. Separate assigned visitors from those who saw a placement. Label synthetic data and explain what evidence would justify a commercial conclusion.

### 11. What I’d do differently on a real webshop

Look back at consent, identity, retention, caching, response times, outages, catalog freshness, conflicting rules, experiment maintenance and development effort. Name one thing worth reusing and one thing worth removing.

**Show** one decision that changed after testing, the evidence behind it and the simpler alternative considered.

## Publishing checklist

Aim for 1,200–2,000 words per article, published every week or two as the work becomes reproducible. Each post should stand alone.

- [ ] Open with a shopper or editor problem and show the result early.
- [ ] Include a short recording or paired screenshots, a focused code example and a surprise or limitation.
- [ ] Identify what Umbraco provides, what Relewise provides and what Blendid implements. Specify versions, data and backoffice setup.
- [ ] Link to a tested revision, the live shop and adjacent articles. Check the hosted shop still demonstrates the claim.
- [ ] Redact email addresses, credentials and visitor identifiers. Label simulated behavior and illustrative numbers.
- [ ] Pull one concrete observation and a short clip into a LinkedIn follow-up.
