(() => {
  'use strict';

  const body = document.body;
  const sidebar = document.getElementById('appSidebar');
  const toggle = document.getElementById('sidebarToggle');
  const closeButton = document.getElementById('sidebarClose');
  const backdrop = document.getElementById('sidebarBackdrop');
  const mobileQuery = window.matchMedia('(max-width: 991.98px)');

  if (!sidebar || !toggle || !backdrop) {
    return;
  }

  let previouslyFocused = null;

  const isOpen = () => body.classList.contains('nav-open');

  const setSidebarState = (open) => {
    body.classList.toggle('nav-open', open);
    toggle.setAttribute('aria-expanded', open ? 'true' : 'false');

    if (mobileQuery.matches) {
      sidebar.toggleAttribute('inert', !open);
      sidebar.setAttribute('aria-hidden', open ? 'false' : 'true');
    } else {
      sidebar.removeAttribute('inert');
      sidebar.removeAttribute('aria-hidden');
    }
  };

  const focusableSelector = [
    'a[href]',
    'button:not([disabled])',
    'input:not([disabled])',
    'select:not([disabled])',
    'textarea:not([disabled])',
    '[tabindex]:not([tabindex="-1"])'
  ].join(',');

  const openSidebar = () => {
    previouslyFocused = document.activeElement;
    setSidebarState(true);

    if (mobileQuery.matches) {
      window.requestAnimationFrame(() => {
        const target = closeButton || sidebar.querySelector(focusableSelector);
        if (target) {
          target.focus();
        }
      });
    }
  };

  const closeSidebar = (restoreFocus = true) => {
    if (!isOpen()) {
      return;
    }

    setSidebarState(false);

    if (restoreFocus && previouslyFocused instanceof HTMLElement) {
      previouslyFocused.focus();
    }
  };

  toggle.addEventListener('click', () => {
    if (isOpen()) {
      closeSidebar();
    } else {
      openSidebar();
    }
  });

  closeButton?.addEventListener('click', () => closeSidebar());
  backdrop.addEventListener('click', () => closeSidebar());

  document.addEventListener('keydown', (event) => {
    if (!isOpen()) {
      return;
    }

    if (event.key === 'Escape') {
      event.preventDefault();
      closeSidebar();
      return;
    }

    if (event.key !== 'Tab' || !mobileQuery.matches) {
      return;
    }

    const focusableElements = Array.from(sidebar.querySelectorAll(focusableSelector))
      .filter((element) => element instanceof HTMLElement && element.offsetParent !== null);

    if (focusableElements.length === 0) {
      event.preventDefault();
      return;
    }

    const first = focusableElements[0];
    const last = focusableElements[focusableElements.length - 1];

    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault();
      first.focus();
    }
  });

  mobileQuery.addEventListener('change', (event) => {
    if (event.matches) {
      if (!isOpen()) {
        sidebar.setAttribute('inert', '');
        sidebar.setAttribute('aria-hidden', 'true');
      }
    } else {
      body.classList.remove('nav-open');
      toggle.setAttribute('aria-expanded', 'false');
      sidebar.removeAttribute('inert');
      sidebar.removeAttribute('aria-hidden');
    }
  });

  setSidebarState(false);
})();
