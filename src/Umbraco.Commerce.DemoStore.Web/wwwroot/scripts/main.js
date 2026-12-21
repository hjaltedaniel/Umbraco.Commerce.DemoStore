(function () {

    /* break us out of any containing iframes */
    if (top != self) { top.location.replace(self.location.href); }

    const menu = document.querySelector('.mast details');
    if (menu) {
        document.addEventListener('click', event => {
            if (!menu.contains(event.target) || event.target.closest('a')) menu.open = false;
        });
        document.addEventListener('focusin', event => {
            if (!menu.contains(event.target)) menu.open = false;
        });
        document.addEventListener('keydown', event => {
            if (event.key === 'Escape' && menu.open) {
                menu.open = false;
                menu.querySelector('summary').focus();
            }
        });
    }
    document.querySelector('.tea-added a, .picks .added')?.focus();
    const quantity = document.querySelector('.pack-quantity input');
    if (quantity) {
        quantity.previousElementSibling.addEventListener('click', () => quantity.stepDown());
        quantity.nextElementSibling.addEventListener('click', () => quantity.stepUp());
    }
    document.querySelectorAll('.product-image__thumb').forEach(link => {
        link.addEventListener('click', event => {
            event.preventDefault();
            document.querySelector('.product-image').src = link.href;
        });
    });
})();
