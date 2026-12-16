(() => {
    const dialog = document.getElementById('image-dialog');
    if (!dialog || typeof dialog.showModal !== 'function') return;
    const image = dialog.querySelector('img');
    document.querySelectorAll('.image-view').forEach(link => {
        link.addEventListener('click', event => {
            event.preventDefault();
            image.src = link.href;
            image.alt = link.querySelector('img').alt;
            dialog.showModal();
        });
    });
    dialog.querySelector('.image-close').addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', event => {
        if (event.target === dialog) dialog.close();
    });
})();
