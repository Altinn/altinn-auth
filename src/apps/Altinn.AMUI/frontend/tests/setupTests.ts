import { expect } from 'vitest';
import '@testing-library/jest-dom';
import * as matchers from '@testing-library/jest-dom/matchers';

import { TEST_BASE_URL, TEST_PARTY_ID, TEST_PARTY_UUID } from './consts';

expect.extend(matchers);

import.meta.env.BASE_URL = TEST_BASE_URL;

// Workaround for the known issue. For more info, see this: https://github.com/jsdom/jsdom/issues/3294#issuecomment-1268330372
HTMLDialogElement.prototype.showModal = function mock(this: HTMLDialogElement) {
  this.open = true;
};
HTMLDialogElement.prototype.close = function mock(this: HTMLDialogElement) {
  this.open = false;
};

// Element.scrollIntoView is not implemented by jsdom, but is used to keep focused list items in view.
Element.prototype.scrollIntoView = function mock() {};

// ResizeObserver is not implemented by jsdom, but is used by the dropdowns in altinn-components.
window.ResizeObserver = class {
  observe() {}
  unobserve() {}
  disconnect() {}
};

// document.getAnimations must be mocked because it is used by the design system, but it is not supported by React Testing Library.
Object.defineProperty(document, 'getAnimations', {
  value: () => [],
  writable: true,
});

Object.defineProperty(window, 'matchMedia', {
  writable: true,
  value: vi.fn().mockImplementation((query) => ({
    matches: false,
    media: query,
    onchange: null,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    dispatchEvent: vi.fn(),
  })),
});
beforeEach(
  () => (document.cookie = `AltinnPartyId=${TEST_PARTY_ID}; AltinnPartyUuid=${TEST_PARTY_UUID}`),
);
