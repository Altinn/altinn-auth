import { useCallback } from 'react';
import { useLocation, useSearchParams } from 'react-router';

const RETURN_TO_PARAM = 'returnTo';

/**
 * Validates that a URL is safe to redirect to (relative path only, same origin)
 */
const isValidReturnUrl = (url: string): boolean => {
  // Must start with a single forward slash (relative path)
  if (!url.startsWith('/')) {
    return false;
  }

  // Prevent protocol-relative URLs (e.g., //evil.com)
  if (url.startsWith('//')) {
    return false;
  }

  // Prevent backslash tricks (e.g., /\evil.com)
  if (url.includes('\\')) {
    return false;
  }

  try {
    // Parse the URL relative to current origin to check for any tricks
    const parsed = new URL(url, window.location.origin);

    // Ensure it stays on the same origin
    if (parsed.origin !== window.location.origin) {
      return false;
    }

    // Block dangerous protocols
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
      return false;
    }

    return true;
  } catch {
    // If URL parsing fails, reject it
    return false;
  }
};

export const useBackUrl = (defaultUrl: string): string => {
  const [searchParams] = useSearchParams();
  const returnTo = searchParams.get(RETURN_TO_PARAM);

  if (returnTo && isValidReturnUrl(returnTo)) {
    return returnTo;
  }

  return defaultUrl;
};

/**
 * Returns a function adding the current location as `returnTo` to a link, so the target page's
 * back link (see useBackUrl) returns to this page with its search and filters intact.
 * Leaves the link unchanged when the current URL has no query parameters to keep.
 */
export const useWithReturnTo = () => {
  const { pathname, search, hash } = useLocation();

  return useCallback(
    (to: string) => {
      if (!search) {
        return to;
      }
      const returnTo = encodeURIComponent(`${pathname}${search}${hash}`);
      return `${to}${to.includes('?') ? '&' : '?'}${RETURN_TO_PARAM}=${returnTo}`;
    },
    [pathname, search, hash],
  );
};
