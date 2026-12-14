import { useCallback } from 'react';
import { useLocation, useNavigate } from 'react-router';

interface UseTabStateOptions {
  tabs: readonly string[];
  defaultTab: string;
  /** Query parameters belonging to one tab's content (e.g. its search), dropped on a tab change. */
  resetParams?: readonly string[];
}

export const useTabState = ({
  tabs,
  defaultTab,
  resetParams,
}: UseTabStateOptions): [string, (value: string) => void] => {
  const { hash, search } = useLocation();
  const navigate = useNavigate();

  const current = hash.replace('#', '');
  const chosenTab = tabs.includes(current) ? current : defaultTab;

  const setChosenTab = useCallback(
    (value: string) => {
      let nextSearch = search;
      if (resetParams?.length && value !== chosenTab) {
        const params = new URLSearchParams(search);
        resetParams.forEach((param) => params.delete(param));
        const query = params.toString();
        nextSearch = query ? `?${query}` : '';
      }
      void navigate(
        { search: nextSearch, hash: value === defaultTab ? '' : `#${value}` },
        { replace: true },
      );
    },
    [navigate, defaultTab, search, resetParams, chosenTab],
  );

  return [chosenTab, setChosenTab];
};
