(() => {
  'use strict';

  // Destructive actions require explicit confirmation. Server-side rules still
  // decide whether a machine may actually be deleted.
  document.querySelectorAll('form[data-confirm]').forEach((form) => {
    form.addEventListener('submit', (event) => {
      const message = form.getAttribute('data-confirm');
      if (message && !window.confirm(message)) {
        event.preventDefault();
      }
    });
  });

  // Live consistency feedback for production quantities. Values are never
  // rewritten; the server remains the authoritative validator.
  const productionForm = document.querySelector('[data-production-form]');
  if (productionForm) {
    const totalInput = productionForm.querySelector('[data-production-total]');
    const goodInput = productionForm.querySelector('[data-production-good]');
    const rejectedInput = productionForm.querySelector('[data-production-rejected]');
    const feedback = productionForm.querySelector('[data-production-consistency]');

    const parse = (input) => {
      const value = Number.parseInt(input?.value ?? '', 10);
      return Number.isFinite(value) ? value : 0;
    };

    const updateConsistency = () => {
      if (!feedback || !totalInput || !goodInput || !rejectedInput) {
        return;
      }

      if (totalInput.value === '' && goodInput.value === '' && rejectedInput.value === '') {
        feedback.textContent = 'Good plus rejected quantity must equal total production.';
        feedback.classList.remove('is-valid', 'is-invalid');
        return;
      }

      const total = parse(totalInput);
      const good = parse(goodInput);
      const rejected = parse(rejectedInput);
      const sum = good + rejected;

      if (total < 0 || good < 0 || rejected < 0) {
        feedback.textContent = 'Production quantities cannot be negative.';
        feedback.classList.add('is-invalid');
        feedback.classList.remove('is-valid');
        return;
      }

      if (sum === total && total > 0) {
        feedback.textContent = `Consistent: ${good.toLocaleString()} good + ${rejected.toLocaleString()} rejected = ${total.toLocaleString()} total.`;
        feedback.classList.add('is-valid');
        feedback.classList.remove('is-invalid');
        return;
      }

      feedback.textContent = `Good + rejected = ${sum.toLocaleString()}; total is ${total.toLocaleString()}. These must match.`;
      feedback.classList.add('is-invalid');
      feedback.classList.remove('is-valid');
    };

    [totalInput, goodInput, rejectedInput].forEach((input) => {
      input?.addEventListener('input', updateConsistency);
    });

    updateConsistency();
    productionForm.setAttribute('data-production-form', 'ready');
  }

  // Downtime duration preview. Overnight events are detected when the end time
  // is earlier than the start time, matching the server-side rule.
  const downtimeForm = document.querySelector('[data-downtime-form]');
  if (downtimeForm) {
    const startInput = downtimeForm.querySelector('[data-downtime-start]');
    const endInput = downtimeForm.querySelector('[data-downtime-end]');
    const feedback = downtimeForm.querySelector('[data-downtime-duration]');

    const toMinutes = (value) => {
      const [hours, minutes] = value.split(':').map((part) => Number.parseInt(part, 10));
      if (!Number.isFinite(hours) || !Number.isFinite(minutes)) {
        return null;
      }

      return hours * 60 + minutes;
    };

    const updateDuration = () => {
      if (!feedback || !startInput || !endInput) {
        return;
      }

      if (!startInput.value || !endInput.value) {
        feedback.textContent = 'Duration will be calculated automatically.';
        feedback.classList.remove('is-valid', 'is-invalid');
        return;
      }

      const start = toMinutes(startInput.value);
      const end = toMinutes(endInput.value);
      if (start === null || end === null) {
        return;
      }

      if (start === end) {
        feedback.textContent = 'Start and end time cannot be equal. The server will reject this event.';
        feedback.classList.add('is-invalid');
        feedback.classList.remove('is-valid');
        return;
      }

      const overnight = end < start;
      const duration = overnight ? end + 24 * 60 - start : end - start;
      const hours = Math.floor(duration / 60);
      const minutes = duration % 60;
      const parts = [];
      if (hours > 0) {
        parts.push(`${hours} h`);
      }
      if (minutes > 0 || hours === 0) {
        parts.push(`${minutes} min`);
      }

      feedback.textContent = `Calculated duration: ${parts.join(' ')}${overnight ? ' (crosses midnight)' : ''}. The server recalculates this value.`;
      feedback.classList.add('is-valid');
      feedback.classList.remove('is-invalid');
    };

    [startInput, endInput].forEach((input) => {
      input?.addEventListener('input', updateDuration);
      input?.addEventListener('change', updateDuration);
    });

    updateDuration();
  }
})();
