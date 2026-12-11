(function () {

    /* break us out of any containing iframes */
    if (top != self) { top.location.replace(self.location.href); }

    // Helpers
    function openMenu(){
        $("#menu-toggle-icon__menu").addClass("hidden");
        $("#menu-toggle-icon__close").removeClass("hidden");
        $("#menu").removeClass("hidden");
    }

    function closeMenu(){
        $("#menu-toggle-icon__menu").removeClass("hidden");
        $("#menu-toggle-icon__close").addClass("hidden");
        $("#menu").addClass("hidden");
    }

    // Initialization
    function initSm(){

        // Bind event handlers
        $("#menu-toggle").on("click", function (){
            if ($("#menu").hasClass("hidden")){
                openMenu();
            } else {
                closeMenu();
            }
        });

    }

    function initMd() {

        // Unbind event handlers
        $("#menu-toggle").off("click");

        // Reset DOM
        closeMenu();
    }

    function initCommon(){

        $("body").on("click", ".product-image__thumb", function (e) {
            e.preventDefault();
            $(".product-image").attr("src", $(this).attr("href"));
        });
    }

    // Setup responsive states
    ssm.addState({
        id: 'sm',
        query: '(max-width: 767px)',
        onEnter: initSm
    });
    
    ssm.addState({
        id: 'md',
        query: '(min-width: 768px)',
        onEnter: initMd
    });

    initCommon();

})();

(() => {
    const onSearchPage = document.getElementById('catalog-search-heading');
    const currentUrl = new URL(window.location.href);
    for (const input of document.querySelectorAll('[data-live-search]')) {
        const form = input.form;
        if (!form.getAttribute('action')) continue;

        const typingHash = `#search-typing-${input.dataset.liveSearch}`;
        const resumed = currentUrl.hash === typingHash;
        if (resumed) {
            currentUrl.hash = '';
            history.replaceState(history.state, '', currentUrl);
            if (input.dataset.liveSearch === 'page') form.classList.replace('hidden', 'flex');
            input.value = currentUrl.searchParams.get('q') ?? '';
            input.focus();
            input.setSelectionRange(input.value.length, input.value.length);
        }
        if (onSearchPage) continue;

        let timer;
        function scheduleSearch(event) {
            clearTimeout(timer);
            const term = input.value.trim();
            if (event.isComposing || !term) return;

            const url = new URL(form.action);
            url.searchParams.set('q', term);
            url.hash = typingHash;

            timer = setTimeout(() => window.location.assign(url), 200);
        }

        input.addEventListener('input', scheduleSearch);
        input.addEventListener('compositionend', scheduleSearch);
        input.addEventListener('blur', () => clearTimeout(timer));
        form.addEventListener('submit', () => clearTimeout(timer));
    }
})();
