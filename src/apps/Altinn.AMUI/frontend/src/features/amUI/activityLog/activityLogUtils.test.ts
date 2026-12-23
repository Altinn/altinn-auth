import type { TFunction } from 'i18next';
import { describe, expect, it } from 'vitest';

import {
  getActivityLogAccessKind,
  getActivityLogColor,
  getActivityLogCounterpart,
  getActivityLogDateFilterLabel,
  getActivityLogEventKey,
  getActivityLogLocale,
  getActivityLogObjectLabel,
  getActivityLogFilterLabel,
  getActivityLogFilterOptions,
  getActivityLogResourceTerm,
  getActivityLogSentence,
  getActivityLogStatusEventKey,
} from './activityLogUtils';
import type { ActivityLogDto } from './types';

// Renders a key with its interpolation values so assertions can see what was passed.
const t = ((key: string, values?: Record<string, unknown>) =>
  values ? `${key}(${JSON.stringify(values)})` : key) as unknown as TFunction<
  'translation',
  undefined
>;

const baseEntry: ActivityLogDto = {
  id: 'entry-1',
  itemId: 'item-1',
  type: 'Assignment',
  subtype: 'Resource',
  trigger: 'Created',
  when: '2025-01-15T11:15:00Z',
  byName: 'Helle Hovedadmin',
  fromId: 'reportee',
  fromName: 'Fysioterapeutene AS',
  toId: 'lise',
  toName: 'Lise Larsen AS',
  resourceName: 'altinn:lonn:read',
};

describe('getActivityLogColor', () => {
  it('is blue for access given and red for access removed', () => {
    expect(getActivityLogColor(baseEntry)).toBe('company');
    expect(getActivityLogColor({ ...baseEntry, trigger: 'Deleted' })).toBe('danger');
    expect(getActivityLogColor({ ...baseEntry, trigger: 'Updated' })).toBe('neutral');
  });

  it('follows the status of a request: blue when approved, red when rejected or removed', () => {
    const request: ActivityLogDto = { ...baseEntry, type: 'Request', subtype: 'Package' };

    expect(getActivityLogColor({ ...request, status: 'Pending' })).toBe('neutral');
    expect(getActivityLogColor({ ...request, trigger: 'Updated', status: 'Approved' })).toBe(
      'company',
    );
    expect(
      getActivityLogColor({ ...request, trigger: 'Updated', status: 'ApprovedWithAdjustments' }),
    ).toBe('company');
    expect(getActivityLogColor({ ...request, trigger: 'Updated', status: 'Rejected' })).toBe(
      'danger',
    );
    expect(getActivityLogColor({ ...request, trigger: 'Updated', status: 'Withdrawn' })).toBe(
      'neutral',
    );
    expect(getActivityLogColor({ ...request, trigger: 'Deleted', status: 'Pending' })).toBe(
      'danger',
    );
  });

  it('is red for a removed request whatever status it had', () => {
    const removed: ActivityLogDto = {
      ...baseEntry,
      type: 'Request',
      subtype: 'Package',
      trigger: 'Deleted',
    };

    expect(getActivityLogColor({ ...removed, status: 'Approved' })).toBe('danger');
    expect(getActivityLogColor({ ...removed, status: 'ApprovedWithAdjustments' })).toBe('danger');
  });
});

describe('getActivityLogCounterpart', () => {
  it('is the receiver when the reportee gave access, and the giver when it received access', () => {
    expect(getActivityLogCounterpart(baseEntry, 'from')).toEqual({
      id: 'lise',
      name: 'Lise Larsen AS',
    });
    expect(getActivityLogCounterpart(baseEntry, 'to')).toEqual({
      id: 'reportee',
      name: 'Fysioterapeutene AS',
    });
  });

  it('is undefined when the side is missing', () => {
    expect(getActivityLogCounterpart({ ...baseEntry, toId: null }, 'from')).toBeUndefined();
  });
});

describe('getActivityLogAccessKind', () => {
  it('is the child record category of the entry', () => {
    expect(getActivityLogAccessKind({ type: 'Assignment', subtype: 'Package' })).toBe('package');
    expect(getActivityLogAccessKind({ type: 'Delegation', subtype: 'Resource' })).toBe('resource');
    expect(getActivityLogAccessKind({ type: 'Assignment', subtype: 'Instance' })).toBe('instance');
  });

  it('is the role for the main record of an assignment, and nothing for that of a delegation', () => {
    expect(getActivityLogAccessKind({ type: 'Assignment', subtype: null })).toBe('role');
    expect(getActivityLogAccessKind({ type: 'Assignment' })).toBe('role');
    expect(getActivityLogAccessKind({ type: 'Delegation', subtype: null })).toBeUndefined();
  });

  it('is nothing for a subtype it does not know', () => {
    const subtype = 'Unknown' as ActivityLogDto['subtype'];
    expect(getActivityLogAccessKind({ type: 'Assignment', subtype })).toBeUndefined();
  });
});

describe('getActivityLogResourceTerm', () => {
  it('calls the resources scopes in the Maskinporten log and single services elsewhere', () => {
    expect(getActivityLogResourceTerm('maskinporten')).toBe('scope');
    expect(getActivityLogResourceTerm('connections')).toBe('resource');
    expect(getActivityLogResourceTerm('request')).toBe('resource');
  });
});

describe('getActivityLogObjectLabel', () => {
  it('names the scope for resource entries in the Maskinporten log', () => {
    expect(getActivityLogObjectLabel(baseEntry, 'maskinporten', t)).toBe(
      'activity_log_page.object.scope({"name":"altinn:lonn:read"})',
    );
  });

  it('names the single service for resource entries in the connections log', () => {
    expect(
      getActivityLogObjectLabel({ ...baseEntry, resourceName: 'A-melding' }, 'connections', t),
    ).toBe('activity_log_page.object.resource({"name":"A-melding"})');
  });

  it('names the package for package entries', () => {
    expect(
      getActivityLogObjectLabel(
        { ...baseEntry, subtype: 'Package', resourceName: null, packageName: 'Lønn' },
        'connections',
        t,
      ),
    ).toBe('activity_log_page.object.package({"name":"Lønn"})');
  });

  it("names the instance's service for instance entries", () => {
    expect(
      getActivityLogObjectLabel(
        { ...baseEntry, subtype: 'Instance', resourceName: 'Søknad om tilskudd' },
        'connections',
        t,
      ),
    ).toBe('activity_log_page.object.instance({"name":"Søknad om tilskudd"})');
  });

  it('names the role for main assignment entries', () => {
    expect(
      getActivityLogObjectLabel(
        { ...baseEntry, subtype: null, roleName: 'Leverandør' },
        'maskinporten',
        t,
      ),
    ).toBe('activity_log_page.object.role({"name":"Leverandør"})');
  });

  it('falls back to a generic label when neither scope nor role is known', () => {
    expect(getActivityLogObjectLabel({ ...baseEntry, subtype: null }, 'maskinporten', t)).toBe(
      'activity_log_page.object.access',
    );
  });

  it('falls back to a generic label for main delegation entries, whose role is the client role', () => {
    expect(
      getActivityLogObjectLabel(
        { ...baseEntry, type: 'Delegation', subtype: null, roleName: 'Regnskapsfører' },
        'connections',
        t,
      ),
    ).toBe('activity_log_page.object.access');
  });
});

describe('getActivityLogStatusEventKey', () => {
  it('adds the status of a request, and is undefined without one', () => {
    expect(
      getActivityLogStatusEventKey({
        ...baseEntry,
        type: 'Request',
        trigger: 'Updated',
        status: 'ApprovedWithAdjustments',
      }),
    ).toBe('activity_log_page.events.request.updated.approvedwithadjustments');
    expect(getActivityLogStatusEventKey(baseEntry)).toBeUndefined();
    expect(getActivityLogStatusEventKey({ ...baseEntry, status: null })).toBeUndefined();
  });
});

describe('getActivityLogEventKey', () => {
  it('is built from the type and trigger', () => {
    expect(getActivityLogEventKey(baseEntry)).toBe('activity_log_page.events.assignment.created');
    expect(getActivityLogEventKey({ ...baseEntry, trigger: 'Deleted' })).toBe(
      'activity_log_page.events.assignment.deleted',
    );
  });
});

describe('getActivityLogSentence', () => {
  it('uses the event template and fills in the names', () => {
    const sentence = getActivityLogSentence({
      entry: baseEntry,
      area: 'maskinporten',
      direction: 'from',
      reporteeName: 'Fysioterapeutene AS',
      t,
      exists: () => true,
    });

    expect(sentence.key).toBe('activity_log_page.events.assignment.created.from');
    expect(sentence.byKey).toBe('activity_log_page.events.assignment.created.by');
    expect(sentence.values).toMatchObject({
      reportee: 'Fysioterapeutene AS',
      counterpart: 'Lise Larsen AS',
      object: 'activity_log_page.object.scope({"name":"altinn:lonn:read"})',
      via: '',
      by: 'Helle Hovedadmin',
    });
  });

  it('names the facilitator in delegation entries', () => {
    const sentence = getActivityLogSentence({
      entry: {
        ...baseEntry,
        type: 'Delegation',
        subtype: 'Package',
        packageName: 'Regnskap',
        viaId: 'regnskapsbyraaet',
        viaName: 'Regnskapsbyrået AS',
      },
      area: 'connections',
      direction: 'to',
      reporteeName: 'Fysioterapeutene AS',
      t,
      exists: () => true,
    });

    expect(sentence.key).toBe('activity_log_page.events.delegation.created.to');
    expect(sentence.byKey).toBe('activity_log_page.events.delegation.created.by');
    expect(sentence.values).toMatchObject({
      counterpart: 'Fysioterapeutene AS',
      object: 'activity_log_page.object.package({"name":"Regnskap"})',
      via: 'Regnskapsbyrået AS',
    });
  });

  it('leaves the via clause out of a delegation entry without a facilitator', () => {
    const sentence = getActivityLogSentence({
      entry: { ...baseEntry, type: 'Delegation', subtype: 'Package', viaName: null },
      area: 'connections',
      direction: 'from',
      reporteeName: 'Fysioterapeutene AS',
      t,
      exists: () => true,
    });

    expect(sentence.key).toBe('activity_log_page.events.assignment.created.from');
    expect(sentence.byKey).toBe('activity_log_page.events.delegation.created.by');
  });

  describe('for a request', () => {
    const request: ActivityLogDto = {
      ...baseEntry,
      type: 'Request',
      subtype: 'Package',
      trigger: 'Updated',
      status: 'Approved',
      resourceName: null,
      packageName: 'Lønn',
    };
    const getSentence = (entry: ActivityLogDto, exists: (key: string) => boolean = () => true) =>
      getActivityLogSentence({
        entry,
        area: 'request',
        direction: 'from',
        reporteeName: 'Fysioterapeutene AS',
        t,
        exists,
      });

    it('uses the sentence for the status the request got, and names the party that was asked', () => {
      const sentence = getSentence(request);

      expect(sentence.key).toBe('activity_log_page.events.request.updated.approved.from');
      expect(sentence.byKey).toBe('activity_log_page.events.request.updated.approved.by');
      expect(sentence.values).toMatchObject({
        counterpart: 'Lise Larsen AS',
        object: 'activity_log_page.object.package({"name":"Lønn"})',
      });
    });

    it('uses the sentence for the trigger when the status has none', () => {
      const sentence = getSentence(
        { ...request, status: 'None' },
        (key) => !key.includes('.none.'),
      );

      expect(sentence.key).toBe('activity_log_page.events.request.updated.from');
      expect(sentence.byKey).toBe('activity_log_page.events.request.updated.by');
    });

    it('uses the sentence for the trigger when the entry has no status', () => {
      const sentence = getSentence({ ...request, subtype: null, trigger: 'Created', status: null });

      expect(sentence.key).toBe('activity_log_page.events.request.created.from');
      expect(sentence.values.object).toBe('activity_log_page.object.access');
    });
  });

  it('falls back to naming the event by its trigger when no template exists', () => {
    const sentence = getActivityLogSentence({
      entry: { ...baseEntry, type: 'Request', byName: null },
      area: 'connections',
      direction: 'from',
      reporteeName: 'Fysioterapeutene AS',
      t,
      exists: (key) => key.startsWith('activity_log_page.events.fallback'),
    });

    expect(sentence.key).toBe('activity_log_page.events.fallback.from');
    expect(sentence.byKey).toBeUndefined();
    expect(sentence.values.typeName).toBe('activity_log_page.trigger.created');
  });
});

describe('getActivityLogLocale', () => {
  it('maps the UI language to a date locale', () => {
    expect(getActivityLogLocale('nb')).toBe('nb-NO');
    expect(getActivityLogLocale('nn')).toBe('nn-NO');
    expect(getActivityLogLocale('en')).toBe('en-GB');
  });
});

describe('getActivityLogFilterOptions', () => {
  it('folds the historical names of a renamed party into one option', () => {
    expect(
      getActivityLogFilterOptions([
        { id: 'lise', name: 'Lise Larsen AS' },
        { id: 'fysio', name: 'Fysio Partner AS' },
        { id: 'lise', name: 'Larsen Fysioterapi AS' },
        { id: 'lise', name: 'Lise Larsen AS' },
      ]),
    ).toEqual([
      { id: 'lise', name: 'Lise Larsen AS / Larsen Fysioterapi AS' },
      { id: 'fysio', name: 'Fysio Partner AS' },
    ]);
  });
});

describe('getActivityLogFilterLabel', () => {
  const options = [
    { id: 'lise', name: 'Lise Larsen AS' },
    { id: 'fysio', name: 'Fysio Partner AS' },
  ];

  const countLabel = (count: number) => `${count} parter`;

  it('is the prefix alone when nothing is selected', () => {
    expect(getActivityLogFilterLabel('Til', undefined, options, countLabel)).toBe('Til');
    expect(getActivityLogFilterLabel('Til', [], options, countLabel)).toBe('Til');
  });

  it('names the selected option after the prefix when there is one', () => {
    expect(getActivityLogFilterLabel('Til', ['lise'], options, countLabel)).toBe(
      'Til: Lise Larsen AS',
    );
  });

  it('counts the selected options when there are several', () => {
    expect(getActivityLogFilterLabel('Til', ['fysio', 'lise'], options, countLabel)).toBe(
      '2 parter',
    );
  });

  it('counts selected ids that are no longer among the options too', () => {
    expect(getActivityLogFilterLabel('Til', ['gone', 'lise'], options, countLabel)).toBe(
      '2 parter',
    );
  });

  it('is the prefix alone when the one selected id is not among the options', () => {
    expect(getActivityLogFilterLabel('Til', ['gone'], options, countLabel)).toBe('Til');
  });
});

describe('getActivityLogDateFilterLabel', () => {
  const locale = 'nb-NO';

  it('is the prefix alone when no dates are chosen', () => {
    expect(getActivityLogDateFilterLabel({ prefix: 'Periode', locale, t })).toBe('Periode');
  });

  it('shows the period when both dates are chosen', () => {
    const label = getActivityLogDateFilterLabel({
      prefix: 'Periode',
      fromDate: '2025-01-01',
      toDate: '2025-02-03',
      locale,
      t,
    });

    expect(label).toMatch(/^Periode: /);
    expect(label).toContain('2025');
    expect(label).toContain('jan');
    expect(label).toContain('feb');
  });

  it('names the open end when only one date is chosen', () => {
    expect(
      getActivityLogDateFilterLabel({ prefix: 'Periode', fromDate: '2025-01-01', locale, t }),
    ).toMatch(/^Periode: activity_log_page\.filter_date_from\(.*2025.*\)$/);
    expect(
      getActivityLogDateFilterLabel({ prefix: 'Periode', toDate: '2025-01-31', locale, t }),
    ).toMatch(/^Periode: activity_log_page\.filter_date_to\(.*2025.*\)$/);
  });

  it('ignores a date that cannot be parsed', () => {
    expect(getActivityLogDateFilterLabel({ prefix: 'Periode', fromDate: 'nope', locale, t })).toBe(
      'Periode',
    );
  });
});
