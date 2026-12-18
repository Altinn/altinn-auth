import { http, HttpResponse } from 'msw';

const createRights = (requestUrl: string) => {
  const resource = new URL(requestUrl).searchParams.get('resource');
  return [
    { key: `${resource}/read`, name: 'Les' },
    { key: `${resource}/write`, name: 'Skriv' },
  ];
};

export const singlerightHandlers = (ACCESSMANAGEMENT_BASE_URL: string) => [
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/singleright/delegation/resources`, () => {
    // BFF returns a list of delegated resources with permissions. Keep shape aligned.
    return HttpResponse.json([
      {
        resource: {
          identifier: 'appid-502',
          title: 'Det magiske klesskapet - lenketjeneste',
          description: 'Det magiske klesskapet',
          rightDescription: 'Gir tilgang til Narnia.',
          resourceOwnerName: 'NARNIA',
          resourceOwnerLogoUrl: 'https://altinncdn.no/orgs/digdir/digdir.png',
          resourceOwnerOrgNumber: '777777777',
          resourceOwnerOrgcode: 'digdir',
          resourceReferences: [],
          resourceType: 'Default',
          delegable: true,
        },
        permissions: [
          {
            from: {
              id: '123',
              name: 'DISKRET NÆR TIGER AS',
              type: 'Organization',
              unitType: 'AS',
              isDeleted: false,
              parent: null,
              children: null,
              partyId: 51329012,
            },
            to: {
              id: '456',
              name: 'SITRONGUL MEDALJONG',
              type: 'Person',
              isDeleted: false,
              parent: null,
              children: null,
              partyId: 50789533,
            },
            via: null,
            role: null,
            viaRole: null,
          },
        ],
      },
    ]);
  }),
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/singleright/:id/rightholder/:id`, () => {
    return HttpResponse.json([]);
  }),
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/singleright/:id/rightholder`, () => {
    return HttpResponse.json([]);
  }),
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/singleright/rightsmeta`, ({ request }) => {
    return HttpResponse.json(createRights(request.url));
  }),
  http.get(`${ACCESSMANAGEMENT_BASE_URL}/singleright/delegationcheck`, ({ request }) => {
    return HttpResponse.json(
      createRights(request.url).map((right) => ({
        right,
        result: true,
        reasonCodes: ['DelegationAccess'],
      })),
    );
  }),
];
