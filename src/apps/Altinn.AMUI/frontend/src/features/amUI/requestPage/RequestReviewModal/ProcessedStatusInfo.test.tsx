import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';

import en from '@/localizations/en.json';
import nb from '@/localizations/no_nb.json';
import nn from '@/localizations/no_nn.json';

import { processedStatusLabelKey, type ProcessedStatus } from '../types';

import { ProcessedStatusInfo } from './ProcessedStatusInfo';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>) =>
    options ? `${key} ${JSON.stringify(options)}` : key;
  return { useTranslation: () => ({ t }) };
});

const statuses = Object.keys(processedStatusLabelKey) as ProcessedStatus[];

describe('ProcessedStatusInfo', () => {
  it.each(statuses)('shows the label of the status %s', (status) => {
    render(<ProcessedStatusInfo status={status} />);

    expect(screen.getByText(processedStatusLabelKey[status])).toBeInTheDocument();
  });

  it('says who approved with adjustments, and when', () => {
    render(
      <ProcessedStatusInfo
        status='approvedWithAdjustments'
        handledAt='2026-03-04T12:00:00Z'
        handledByName='Kari Nordmann'
      />,
    );

    const text = screen.getByText(/request_page\.review_handled_by/).textContent;
    expect(text).toContain('"status":"request_page.review_approved_with_adjustments"');
    expect(text).toContain('Kari Nordmann');
  });

  it.each([
    ['English', en],
    ['Bokmål', nb],
    ['Nynorsk', nn],
  ])('has a text for every status in %s', (_language, texts) => {
    const requestPageTexts = texts.request_page as Record<string, string>;

    for (const status of statuses) {
      const key = processedStatusLabelKey[status].replace('request_page.', '');
      expect(requestPageTexts[key], `${status}`).toBeTruthy();
    }
  });
});
