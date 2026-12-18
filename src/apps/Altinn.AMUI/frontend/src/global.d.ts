export {};

declare global {
  interface Window {
    featureFlags: {
      showHandledRequests: boolean;
      showIdPortenAuthorizations: boolean;
      enableSkyra: boolean;
      enableSingleRightsTabInPoaOverview: boolean;
      enableActivityLog: boolean;
      showSettingsPageServiceAnnouncement: boolean;
      showRolesRemovedAlert: boolean;
      showAlertTopBanner: boolean;
      enableBankruptcyEstateAdministration: boolean;
      enableRequestRightKeys: boolean;
      showSystemUsersAsRightHolders: boolean;
    };
  }
}
