// Keeps the form for a filament in step with what is typed. The server renders the same
// state from what was sent, so this only saves the round trip.
document.addEventListener('input', event => {
    const form = event.target.closest?.('form[data-filament-form]');
    if (!form) {
        return;
    }

    const changed = event.target;
    if (changed.matches('[data-color-name]')) {
        // Suggest the name of the palette colour, unless the user has written one of their own.
        // A name that is one of the palette's was suggested, also on a page the server sent back.
        const name = form.querySelector('[data-color-name-field]');
        const suggestions = [...form.querySelectorAll('[data-color-name]')].map(color => color.dataset.colorName);
        if (name.value === '' || suggestions.includes(name.value)) {
            name.value = changed.dataset.colorName;
        }
    } else if (changed.matches('[data-custom-color-value]')) {
        form.querySelector('[data-custom-color]').checked = true;
    }

    const unopened = form.querySelector('[data-unopened]');
    const remaining = form.querySelector('[data-remaining]');
    // Whole numbers as written in German, "1.000" included; the server reads them the same way.
    // The form for editing one filament has no count.
    const count = form.querySelector('[data-count]')?.value.trim() ?? '';
    const several = /^(\d+|\d{1,3}(\.\d{3})+)$/.test(count) && parseInt(count.replaceAll('.', ''), 10) > 1;
    if (several) {
        unopened.checked = true;
    }

    unopened.setAttribute('aria-disabled', several ? 'true' : 'false');
    const severalHint = form.querySelector('[data-several-hint]');
    if (severalHint) {
        severalHint.hidden = !several;
    }

    const asksForRemaining = !several && !unopened.checked;
    form.querySelector('[data-remaining-field]').hidden = !asksForRemaining;
    remaining.disabled = !asksForRemaining;
    if (changed === unopened && asksForRemaining && remaining.value === '') {
        // An opened filament starts out full, like an unopened one.
        remaining.value = form.querySelector('[data-nominal-weight]').value;
    }
});

// "Unopened" is fixed while several filaments are asked for.
document.addEventListener('click', event => {
    if (event.target.matches?.('form[data-filament-form] [data-unopened][aria-disabled="true"]')) {
        event.preventDefault();
    }
});

// The slider and the exact value in the sheet of a filament are two ways to one remaining amount.
// Only the exact value is sent, so the sheet works without this too.
document.addEventListener('input', event => {
    const form = event.target.closest?.('form[data-set-remaining]');
    if (!form) {
        return;
    }

    const slider = form.querySelector('[data-remaining-slider]');
    const grams = form.querySelector('[data-remaining-grams]');
    if (event.target === slider) {
        grams.value = slider.value;
    } else if (event.target === grams) {
        const text = grams.value.trim();
        if (/^(\d+|\d{1,3}(\.\d{3})+)$/.test(text)) {
            slider.value = parseInt(text.replaceAll('.', ''), 10);
        }
    }
});

// A size chip of a catalogue variant fills in nominal weight and diameter. It is also a link
// that asks the server for the same, so it works without this; this keeps what was typed.
document.addEventListener('click', event => {
    const chip = event.target.closest?.('form[data-filament-form] [data-sizes] a[data-size-weight]');
    if (!chip) {
        return;
    }

    event.preventDefault();
    const form = chip.closest('form');
    form.querySelector('[data-nominal-weight]').value = chip.dataset.sizeWeight;
    form.querySelector('select[name="Input.Diameter"]').value = chip.dataset.sizeDiameter;
    for (const other of form.querySelectorAll('[data-sizes] a')) {
        const chosen = other === chip;
        other.classList.toggle('btn-primary', chosen);
        other.classList.toggle('btn-outline-secondary', !chosen);
        if (chosen) {
            other.setAttribute('aria-current', 'true');
        } else {
            other.removeAttribute('aria-current');
        }
    }

    // Keeps the remaining amount and the rest of the form in step, as typing would.
    form.querySelector('[data-nominal-weight]').dispatchEvent(new Event('input', { bubbles: true }));
}, { capture: true }); // before Blazor's enhanced navigation follows the link
