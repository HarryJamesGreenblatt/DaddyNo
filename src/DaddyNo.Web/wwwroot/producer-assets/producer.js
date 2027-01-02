function wireLibrary() {
    const library = document.querySelector('[data-project-library]');
    if (!library) return;

    const filters = library.querySelector('[data-library-filters]');
    const buttons = filters.querySelectorAll('[data-filter]');
    const cards = library.querySelectorAll('[data-project-status]');
    filters.hidden = false;

    for (const button of buttons) {
        button.addEventListener('click', () => {
            let visible = 0;
            for (const card of cards) {
                card.hidden = button.dataset.filter !== 'all' && card.dataset.projectStatus !== button.dataset.filter;
                if (!card.hidden) visible++;
            }
            for (const option of buttons) option.setAttribute('aria-pressed', String(option === button));
            library.querySelector('[data-library-empty]').hidden = visible !== 0;
            library.querySelector('[data-library-count]').textContent = `${visible} ${visible === 1 ? 'project' : 'projects'} shown`;
        });
    }
}

function wireSlugSuggestion() {
    const title = document.querySelector('[data-slug-source]');
    const slug = document.querySelector('[data-slug-target]');
    if (!title || !slug) return;

    let customized = slug.value !== '';
    slug.addEventListener('input', () => { customized = slug.value !== ''; });
    title.addEventListener('input', () => {
        if (customized) return;
        slug.value = title.value.normalize('NFKD').replace(/\p{M}/gu, '').toLowerCase()
            .replace(/[^a-z0-9]+/g, '-').replace(/^-/, '').slice(0, slug.maxLength).replace(/-$/, '');
    });
}

function wireReview() {
    const review = document.querySelector('[data-review-media]');
    if (!review) return;

    const controls = review.querySelector('[data-media-controls]');
    const buttons = controls.querySelectorAll('[data-preview]');
    const panels = review.querySelectorAll('.preview-panel');
    const select = (selected) => {
        for (const button of buttons) button.setAttribute('aria-pressed', String(button === selected));
        for (const panel of panels) {
            panel.hidden = panel.id !== selected.dataset.preview;
            if (panel.hidden) panel.querySelector('video')?.pause();
        }
    };

    for (const button of buttons) button.addEventListener('click', () => {
        select(button);
        if (button.dataset.preview === 'quick-preview' && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
            const teaser = review.querySelector('#quick-preview video');
            if (teaser) void teaser.play().catch(() => {});
        }
    });
    select(buttons[0]);
    controls.hidden = false;
}

function wirePreviewProgress() {
    const status = document.querySelector('[data-preview-wait]');
    if (!status) return;

    async function check() {
        try {
            const response = await fetch(status.dataset.previewWait);
            if (!response.ok) return;
            if (!(await response.json()).pending) {
                status.textContent = 'Preview processing finished. Refresh to review the result.';
                return;
            }
            window.setTimeout(check, 2500);
        } catch {
            // The refresh link remains available if polling fails.
        }
    }
    window.setTimeout(check, 2500);
}

function wireDeleteConfirmation() {
    const dialog = document.querySelector('#delete-confirmation');
    if (typeof dialog?.showModal !== 'function' || dialog.open) return;

    const trigger = document.querySelector('[data-delete-open]');
    const cancel = dialog.querySelector('[data-delete-cancel]');
    trigger.addEventListener('click', () => dialog.showModal());
    cancel.addEventListener('click', event => {
        event.preventDefault();
        dialog.close();
    });
    dialog.addEventListener('close', () => trigger.focus());
    document.querySelector('[data-delete-fallback]').hidden = true;
    trigger.hidden = false;
}

wireLibrary();
wireSlugSuggestion();
wireReview();
wirePreviewProgress();
wireDeleteConfirmation();
