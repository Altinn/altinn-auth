import { http, HttpResponse } from 'msw';

import packages from './data/packages.json';

const createResource = (identifier: string, title: string, description: string) => ({
  identifier,
  title,
  description,
  rightDescription: `Gir tilgang til ${title}.`,
  resourceOwnerName: 'Skatteetaten',
  resourceOwnerLogoUrl: 'https://altinncdn.no/orgs/skd/skd.png',
  resourceOwnerOrgNumber: '974761076',
  resourceOwnerOrgcode: 'skd',
  resourceReferences: [],
  resourceType: 'GenericAccessResource',
  delegable: true,
});

const requestedResources = [
  createResource('skd-skattemelding', 'Skattemelding', 'Levere skattemelding.'),
  createResource('skd-mva-melding', 'Mva-melding', 'Levere mva-melding.'),
  createResource('skd-a-melding', 'A-melding', 'Levere a-melding.'),
];

const requestedPackages = packages.flatMap((area) => area.accessPackages).slice(0, 2);

// Must add up to numberOfRequests in RequestsTabPanel.stories.tsx. Other parties get all of them.
const requestCounts: Record<string, { resources: number; packages: number }> = {
  'party-6': { resources: 1, packages: 1 },
  'party-7': { resources: 1, packages: 0 },
  'party-10': { resources: 0, packages: 1 },
  'party-h1': { resources: 1, packages: 1 },
  'party-h3': { resources: 2, packages: 1 },
  'party-h4': { resources: 1, packages: 0 },
};

const createReceivedRequests = (requestUrl: string, type: 'resource' | 'package') => {
  const { searchParams } = new URL(requestUrl);
  const from = searchParams.get('from') ?? '';
  const statuses = searchParams.getAll('status');
  const counts = requestCounts[from];
  const items =
    type === 'resource'
      ? requestedResources.slice(0, counts?.resources).map((resource) => ({ resource }))
      : requestedPackages.slice(0, counts?.packages).map((pkg) => ({ package: pkg }));

  return items.map((item, index) => ({
    id: `${from}-${type}-${index}`,
    type,
    status: statuses[index % statuses.length] ?? 'Pending',
    lastUpdated: '2025-04-03T10:00:00Z',
    lastUpdatedByName: 'Kari Nordmann',
    ...item,
  }));
};

export const requestHandlers = (ACCESSMANAGEMENT_BASE_URL: string) => [
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/request/sent`, () => {
    return HttpResponse.json([]);
  }),
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/request/received/resource`, ({ request }) => {
    return HttpResponse.json(createReceivedRequests(request.url, 'resource'));
  }),
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/request/received/package`, ({ request }) => {
    return HttpResponse.json(createReceivedRequests(request.url, 'package'));
  }),
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/request/received/count/subunits`, () => {
    return HttpResponse.json([
      {
        party: {
          id: '0195efb8-7c80-7cb0-a2b6-8f5c1e4b2a11',
          name: 'LEVENDE KUNSTIG APE AVD OSLO',
          type: 'Organization',
          unitType: 'BEDR',
          organizationIdentifier: '910000001',
          isDeleted: false,
        },
        count: 3,
      },
      {
        party: {
          id: '0195efb8-7c80-7cb0-a2b6-8f5c1e4b2a12',
          name: 'LEVENDE KUNSTIG APE AVD BERGEN',
          type: 'Organization',
          unitType: 'BEDR',
          organizationIdentifier: '910000002',
          isDeleted: false,
        },
        count: 1,
      },
      {
        party: {
          id: '0195efb8-7c80-7cb0-a2b6-8f5c1e4b2a13',
          name: 'LEVENDE KUNSTIG APE AVD TROMSØ',
          type: 'Organization',
          unitType: 'BEDR',
          organizationIdentifier: '910000003',
          isDeleted: false,
        },
        count: 0,
      },
    ]);
  }),
];
