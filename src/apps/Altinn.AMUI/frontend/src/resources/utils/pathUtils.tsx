import { getCookie } from '../Cookie/CookieMethods';

export enum Environment {
  TT02 = 'tt02',
  PROD = 'prod',
  AT22 = 'at22',
  AT23 = 'at23',
  YT01 = 'yt01',
}

export const getEnv = () => {
  const host = window.location.host;
  if (host.includes('tt02')) {
    return Environment.TT02;
  }
  if (host.includes('at22')) {
    return Environment.AT22;
  }
  if (host.includes('at23')) {
    return Environment.AT23;
  }
  if (host.includes('yt01')) {
    return Environment.YT01;
  }
  return Environment.PROD;
};

export const getAmStartPageUrl = () => {
  return getAmBaseUrl() + 'ui/';
};

const getInfoPortalHost = () => {
  const env = getEnv();
  switch (env) {
    case Environment.TT02:
      return 'https://info.tt02.altinn.no/';
    case Environment.YT01:
      return 'https://info.yt01.altinn.cloud/';
    case Environment.AT22:
      return 'https://info.at22.altinn.cloud/';
    case Environment.AT23:
      return 'https://info.at23.altinn.cloud/';
    case Environment.PROD:
      return 'https://info.altinn.no/';
    default:
      return 'https://info.altinn.no/';
  }
};

type InfoPortalLanguage = 'nb' | 'nn' | 'en';

// Accepts the i18n language codes (no_nb, no_nn, en), the LanguageCode values (nb, nn, en) and
// browser detected regional codes such as en-US or nn-NO, which i18next keeps in i18n.language.
const getInfoPortalLanguage = (language?: string | null): InfoPortalLanguage => {
  if (language?.startsWith('en')) return 'en';
  if (language === 'no_nn' || language?.startsWith('nn')) return 'nn';
  return 'nb';
};

export const getAltinnStartPageUrl = (languageOverride?: string) => {
  const language = getInfoPortalLanguage(languageOverride ?? getCookie('selectedLanguage'));
  const languagePrefix = language === 'nb' ? '' : `${language}/`;
  return getInfoPortalHost() + languagePrefix;
};

// Language specific paths on the info portal. Keep in sync with the equivalent table in Arbeidsflate
// (dialogporten-frontend, packages/frontend/src/auth/url.ts).
const INFO_PORTAL_PATHS = {
  formsOverview: { nb: 'skjemaoversikt/', en: 'en/forms-overview/', nn: 'nn/skjemaoversikt/' },
  search: { nb: 'sok/', en: 'en/search/', nn: 'nn/sok/' },
  startNewBusiness: {
    nb: 'starte-og-drive/',
    en: 'en/start-and-run-business/',
    nn: 'nn/starte-og-drive/',
  },
  help: { nb: 'hjelp/', en: 'en/help/', nn: 'nn/hjelp/' },
  accessManagementHelp: {
    nb: 'hjelp/tilgang-og-fullmakt/',
    en: 'en/help/access-and-power-of-attorney/',
    nn: 'nn/hjelp/tilgang-og-fullmakt/',
  },
  aboutAltinn: { nb: 'om-altinn/', en: 'en/about-altinn/', nn: 'nn/om-altinn/' },
  serviceAnnouncements: {
    nb: 'om-altinn/driftsmeldinger/',
    en: 'en/about-altinn/service-announcements/',
    nn: 'nn/om-altinn/driftsmeldingar/',
  },
  privacy: {
    nb: 'om-altinn/personvern/',
    en: 'en/about-altinn/privacy/',
    nn: 'nn/om-altinn/personvern/',
  },
  accessibility: {
    nb: 'om-altinn/tilgjengelighet/',
    en: 'en/about-altinn/accessibility/',
    nn: 'nn/om-altinn/tilgjengelegheit-paa-altinnno/',
  },
} satisfies Record<string, Record<InfoPortalLanguage, string>>;

export type InfoPortalPage = keyof typeof INFO_PORTAL_PATHS;

export const getInfoPortalLink = (page: InfoPortalPage, languageOverride?: string) => {
  const language = getInfoPortalLanguage(languageOverride ?? getCookie('selectedLanguage'));
  return getInfoPortalHost() + INFO_PORTAL_PATHS[page][language];
};

export const getHostUrl = () => {
  const env = getEnv();
  switch (env) {
    case Environment.TT02:
      return 'https://tt02.altinn.no/';
    case Environment.YT01:
      return 'https://yt01.altinn.cloud/';
    case Environment.AT22:
      return 'https://at22.altinn.cloud/';
    case Environment.AT23:
      return 'https://at23.altinn.cloud/';
    case Environment.PROD:
      return 'https://altinn.no/';
    default:
      return 'https://altinn.no/';
  }
};

export const getAfUrl = () => {
  const env = getEnv();
  switch (env) {
    case Environment.TT02:
      return 'https://af.tt02.altinn.no/';
    case Environment.AT22:
      return 'https://af.at23.altinn.cloud/';
    case Environment.AT23:
      return 'https://af.at23.altinn.cloud/';
    case Environment.YT01:
      return 'https://af.yt01.altinn.cloud/';
    case Environment.PROD:
      return 'https://af.altinn.no/';
    default:
      return 'https://af.altinn.no/';
  }
};

export const getPlatformUrl = () => {
  const env = getEnv();
  switch (env) {
    case Environment.TT02:
      return 'https://platform.tt02.altinn.no/';
    case Environment.YT01:
      return 'https://platform.yt01.altinn.cloud/';
    case Environment.AT22:
      return 'https://platform.at22.altinn.cloud/';
    case Environment.AT23:
      return 'https://platform.at23.altinn.cloud/';
    case Environment.PROD:
      return 'https://platform.altinn.no/';
    default:
      return 'https://platform.altinn.no/';
  }
};

export const getAmBaseUrl = () => {
  const env = getEnv();
  switch (env) {
    case Environment.TT02:
      return 'https://am.ui.tt02.altinn.no/accessmanagement/';
    case Environment.YT01:
      return 'https://am.ui.yt01.altinn.cloud/accessmanagement/';
    case Environment.AT22:
      return 'https://am.ui.at22.altinn.cloud/accessmanagement/';
    case Environment.AT23:
      return 'https://am.ui.at23.altinn.cloud/accessmanagement/';
    case Environment.PROD:
      return 'https://am.ui.altinn.no/accessmanagement/';
    default:
      return 'https://am.ui.altinn.no/accessmanagement/';
  }
};

export const getLogoutUrl = (): string => {
  return `${getPlatformUrl()}authentication/api/v1/logout`;
};

export const getLoginUrl = (): string => {
  const goTo = encodeURIComponent(getAmStartPageUrl());
  return `${getPlatformUrl()}authentication/api/v1/authentication?goto=${goTo}`;
};
