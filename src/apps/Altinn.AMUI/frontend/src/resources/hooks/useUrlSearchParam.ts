import { useCallback, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useLocation, useNavigate } from 'react-router';

/** Query parameter holding a list page's search phrase. */
export const SEARCH_PARAM = 'search';
/** Query parameter holding the selected service owners, by org code. Can repeat. */
export const ORG_PARAM = 'org';
/** Query parameter holding the selected client roles. Can repeat. */
export const ROLE_PARAM = 'role';

/**
 * Returns a stable function that rewrites the current URL's query parameters in place (replacing
 * the history entry), keeping the path and hash. Does nothing when the parameters are unchanged,
 * so it is safe to call from effects.
 */
export const useUpdateSearchParams = () => {
  const location = useLocation();
  const navigate = useNavigate();
  const locationRef = useRef(location);

  // Layout effects run before any passive effect, so effects calling the updater see this render's
  // location.
  useLayoutEffect(() => {
    locationRef.current = location;
  });

  return useCallback(
    (update: (params: URLSearchParams) => void) => {
      const { pathname, search, hash } = locationRef.current;
      const params = new URLSearchParams(search);
      update(params);
      const nextQuery = params.toString();
      if (nextQuery === new URLSearchParams(search).toString()) {
        return;
      }
      const nextSearch = nextQuery ? `?${nextQuery}` : '';
      // Lets a second update before the next render build on this one.
      locationRef.current = { ...locationRef.current, search: nextSearch };
      void navigate({ pathname, search: nextSearch, hash }, { replace: true });
    },
    [navigate],
  );
};

/**
 * A string kept in the URL query parameter `key`, so it survives navigating away and back.
 * An empty value removes the parameter. With `enabled` false it is plain component state instead.
 */
export const useUrlSearchParam = (
  key: string,
  enabled = true,
): [string, (value: string) => void] => {
  const { search } = useLocation();
  const updateSearchParams = useUpdateSearchParams();
  const [localValue, setLocalValue] = useState('');

  const urlValue = useMemo(() => new URLSearchParams(search).get(key) ?? '', [search, key]);

  const setUrlValue = useCallback(
    (value: string) =>
      updateSearchParams((params) => {
        if (value) {
          params.set(key, value);
        } else {
          params.delete(key);
        }
      }),
    [updateSearchParams, key],
  );

  return enabled ? [urlValue, setUrlValue] : [localValue, setLocalValue];
};

/**
 * A list of strings kept in the URL as the repeated query parameter `key` (`?org=a&org=b`).
 * With `enabled` false it is plain component state instead.
 */
export const useUrlSearchParamList = (
  key: string,
  enabled = true,
): [string[], (values: string[]) => void] => {
  const { search } = useLocation();
  const updateSearchParams = useUpdateSearchParams();
  const [localValues, setLocalValues] = useState<string[]>([]);

  const urlValues = useMemo(() => new URLSearchParams(search).getAll(key), [search, key]);

  const setUrlValues = useCallback(
    (values: string[]) =>
      updateSearchParams((params) => {
        params.delete(key);
        values.forEach((value) => params.append(key, value));
      }),
    [updateSearchParams, key],
  );

  return enabled ? [urlValues, setUrlValues] : [localValues, setLocalValues];
};
