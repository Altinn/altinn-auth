import { useEffect } from 'react';
import { useSearchParams } from 'react-router';

import { getCookie } from '@/resources/Cookie/CookieMethods';
import {
  isSamePartyUuid,
  redirectToChangeReporteeAndRedirect,
} from '@/resources/utils/changeReporteeUtils';

/** Query parameter added to the return url when redirecting to change reportee. */
export const PARTY_SWITCH_ATTEMPTED_PARAM = 'partyswitch';

interface RedirectToRequestPartyResult {
  /** The currently selected party uuid (from the `AltinnPartyUuid` cookie). */
  partyUuid: string;
  /** True while a redirect to switch party is pending. */
  isChangingParty: boolean;
  /** True when a party switch was already attempted but the active party still doesn't match. */
  hasPartySwitchFailed: boolean;
}

/**
 * Redirects the user to change their active reportee when a request belongs to a
 * different party than the one currently selected, then returns to the current
 * page once the reportee has been switched. Redirects at most once per page load chain.
 *
 * @param requestPartyUuid the party the request belongs to (from the loaded request).
 * Pass `undefined` to disable the redirect.
 */
export const useRedirectToRequestParty = (
  requestPartyUuid: string | undefined,
): RedirectToRequestPartyResult => {
  const partyUuid = getCookie('AltinnPartyUuid');
  const [searchParams, setSearchParams] = useSearchParams();
  const hasAttemptedSwitch = searchParams.has(PARTY_SWITCH_ATTEMPTED_PARAM);

  const isMismatch = !!requestPartyUuid && !isSamePartyUuid(requestPartyUuid, partyUuid);
  const hasPartySwitchFailed = isMismatch && hasAttemptedSwitch;
  const isChangingParty = isMismatch && !hasAttemptedSwitch;

  useEffect(() => {
    if (isChangingParty && requestPartyUuid) {
      const returnUrl = new URL(window.location.href);
      returnUrl.searchParams.set(PARTY_SWITCH_ATTEMPTED_PARAM, '1');
      redirectToChangeReporteeAndRedirect(requestPartyUuid, returnUrl.toString());
    }
  }, [isChangingParty, requestPartyUuid]);

  useEffect(() => {
    // The switch succeeded: drop the marker so a later reload can redirect again if needed.
    if (requestPartyUuid && !isMismatch && hasAttemptedSwitch) {
      setSearchParams(
        (params) => {
          params.delete(PARTY_SWITCH_ATTEMPTED_PARAM);
          return params;
        },
        { replace: true },
      );
    }
  }, [requestPartyUuid, isMismatch, hasAttemptedSwitch, setSearchParams]);

  return { partyUuid, isChangingParty, hasPartySwitchFailed };
};
