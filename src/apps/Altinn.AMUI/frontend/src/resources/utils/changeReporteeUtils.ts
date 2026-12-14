import { GeneralPath } from '@/routes/paths';

import { getAmBaseUrl } from './pathUtils';

/**
 * Compares two party uuids case-insensitively. The AltinnPartyUuid cookie is shared across
 * Altinn apps, so we can't rely on every writer formatting the uuid in lowercase.
 */
export const isSamePartyUuid = (a: string | null | undefined, b: string | null | undefined) =>
  !!a && !!b && a.trim().toLowerCase() === b.trim().toLowerCase();

export const getDefaultChangeReporteeRedirectTarget = () =>
  new URL(`${window.location.origin}${GeneralPath.BasePath}`).toString();

export const getChangeReporteeAndRedirectUrl = (
  accountUuid: string,
  goTo = getDefaultChangeReporteeRedirectTarget(),
) => {
  const changeUrl = new URL(`${getAmBaseUrl()}api/v1/reportee/changeandredirect/`);
  changeUrl.searchParams.set('partyUuid', accountUuid);
  changeUrl.searchParams.set('goTo', goTo);

  return changeUrl.toString();
};

export const redirectToChangeReporteeAndRedirect = (
  accountUuid: string,
  goTo = getDefaultChangeReporteeRedirectTarget(),
) => {
  window.location.href = getChangeReporteeAndRedirectUrl(accountUuid, goTo);
};
