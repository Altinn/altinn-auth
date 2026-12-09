import type { Locator, Page } from '@playwright/test';
import { expect } from '@playwright/test';

import { HTML_LANG, Language, LanguageMenu } from './LanguageMenu';
import type { LoginPage } from './LoginPage';

export class AktorvalgHeader {
  readonly page: Page;
  readonly infoportalLogo: Locator;
  readonly searchButton: Locator;
  readonly menuButton: Locator;
  readonly dummy: Locator;
  readonly searchBar: Locator;
  readonly menuNavigation: Locator;
  readonly menuInbox: Locator;
  readonly menuAccessManagement: Locator;
  readonly menuApps: Locator;
  readonly menuStartCompany: Locator;
  readonly menuHelp: Locator;
  readonly menuLanguage: Locator;
  readonly menuProfile: Locator;
  readonly menuLogout: Locator;
  readonly aktorvalgSearch: Locator;
  readonly showDeletedSwitch: Locator;
  readonly languageMenu: LanguageMenu;
  readonly VisibleActors: Locator;
  readonly addFavoriteButtons: Locator;
  readonly removeFavoriteButtons: Locator;
  readonly closeMenuButton: Locator;
  readonly deletedActorBadge: Locator;

  constructor(
    page: Page,
    private readonly login: LoginPage,
  ) {
    this.page = page;
    this.infoportalLogo = this.page.getByRole('link', { name: 'Gå til forsiden' });
    this.searchButton = this.page.getByText('Søk på altinn.no', { exact: true });
    this.menuButton = this.page.getByRole('button', { name: /^(Menu|Meny)$/ });
    this.dummy = this.page.getByRole('link', { name: 'Sjekk innboks' });
    this.searchBar = this.page.getByRole('searchbox', { name: 'Søk' });

    // Menu / Navigation
    this.menuNavigation = this.page.getByRole('navigation', { name: /^(Menu|Meny)$/ });
    this.menuInbox = this.menuItem('Innboks');
    this.menuAccessManagement = this.menuItem('Tilgangsstyring');
    this.menuApps = this.menuItem('Alle skjema og tjenester');
    this.menuStartCompany = this.menuItem('Starte og drive bedrift');
    this.menuHelp = this.menuItem('Trenger du hjelp?');
    this.menuLanguage = this.menuItem('Språk/language');
    this.menuProfile = this.menuItem('Din profil');

    this.menuLogout = this.page.getByRole('button', { name: 'Logg ut' });
    this.aktorvalgSearch = this.page.getByRole('searchbox');
    this.showDeletedSwitch = this.page.getByRole('switch', { name: 'Vis slettede' });
    this.languageMenu = new LanguageMenu(page);
    this.addFavoriteButtons = this.page.getByRole('button', { name: /Legg til i favoritt(er|ar)/ });
    this.removeFavoriteButtons = this.page.getByRole('button', {
      name: /Fjern fr[aå] favoritt(er|ar)/,
    });
    this.closeMenuButton = this.page.locator('span', { hasText: 'Meny' });
    this.deletedActorBadge = this.page.getByText('Slettet');

    const actorDetails = this.page
      .getByText('Født:', { exact: false })
      .or(this.page.getByText('Org.nr', { exact: false }));

    this.VisibleActors = this.page
      .getByRole('listitem')
      .getByRole('button')
      .filter({ has: actorDetails });
  }

  private menuItem(label: string): Locator {
    return this.menuNavigation.getByLabel(label);
  }

  private actorOption(actorName: string): Locator {
    return this.page.getByLabel(actorName).first();
  }

  private selectedActorButton(actorName: string): Locator {
    return this.page.getByRole('button', { name: actorName }).first();
  }

  private deletedActorOption(actorName: string): Locator {
    return this.page
      .getByRole('listitem')
      .filter({ hasText: actorName })
      .filter({ has: this.deletedActorBadge })
      .first();
  }

  async goToSelectActor(actorName: string) {
    await expect(this.actorOption(actorName)).toBeVisible();
    await this.actorOption(actorName).click();
  }

  async selectActorFromHeaderMenu(actorName: string) {
    await this.login.selectActor(actorName);
  }

  async selectSubOrgFromHeaderMenu(orgName: string) {
    const subOrg = this.page.getByText(orgName).nth(1);
    await expect(subOrg).toBeVisible();
    await subOrg.click();
  }

  async orgExistsInAktorvalg(orgName: string) {
    await expect(this.page.getByText(orgName).first()).toBeVisible();
  }

  async orgIsNotClickableInAktorvalg(orgName: string) {
    const actor = this.page.getByText(orgName).first();
    await expect(actor).toBeVisible();
    const isDisabled = await actor.isDisabled();
    const ariaDisabled = await actor.getAttribute('aria-disabled');
    const pointerEvents = await actor.evaluate(
      (element) => window.getComputedStyle(element).pointerEvents,
    );
    if (isDisabled || ariaDisabled === 'true' || pointerEvents === 'none') {
      return;
    }
    throw new Error(`Forventet å ikke kunne klikke på ${orgName}, men den var klikkbar.`);
  }

  async subOrgExistsInAktorvalg(orgName: string) {
    await expect(this.page.getByText(orgName).nth(1)).toBeVisible();
  }

  async currentlySelectedActor(actorName: string) {
    await expect(this.selectedActorButton(actorName)).toBeVisible();
  }

  async goToInfoportal() {
    await this.infoportalLogo.click();
    await expect(this.dummy).toBeVisible();
  }

  async goToInbox() {
    await this.menuButton.click();
    await this.menuInbox.click();
    await this.closePopups();
  }

  async goToAccessManagement() {
    await this.menuButton.click();
    await this.menuAccessManagement.click();
  }

  async goToProfile() {
    await this.menuButton.click();
    await this.menuProfile.click();
    await this.closePopups();
  }

  async typeInSearchField(text: string) {
    await this.aktorvalgSearch.fill(text);
  }

  async actorIsListed(name: string) {
    await expect(this.page.getByLabel(name).first()).toBeVisible();
  }

  async checkAllMenuButtons() {
    await this.menuButton.click();
    await expect(this.searchButton).toBeVisible();
    await expect(this.menuInbox).toBeVisible();
    await expect(this.menuAccessManagement).toBeVisible();
    await expect(this.menuApps).toBeVisible();
    await expect(this.menuStartCompany).toBeVisible();
    await expect(this.menuHelp).toBeVisible();
    await expect(this.menuProfile).toBeVisible();
    await expect(this.menuLanguage).toBeVisible();
    await expect(this.menuLogout).toBeVisible();
    await expect(this.closeMenuButton).toBeVisible();
  }

  async clickFavorite() {
    await this.addFavoriteButtons.first().click();
    await expect(this.removeFavoriteButtons.first()).toBeVisible();
  }

  async removeAllFavorites() {
    const unfavoriteButtons = await this.removeFavoriteButtons.all();
    for (const button of unfavoriteButtons) {
      await button.click();
    }
  }

  async unfavoriteFirstActor() {
    await this.removeFavoriteButtons.first().click();
    await expect(this.removeFavoriteButtons).toHaveCount(0);
  }

  async checkShowDeletedSwitch() {
    const isChecked = await this.showDeletedSwitch.isChecked();
    if (!isChecked) {
      await this.showDeletedSwitch.click();
    }
  }

  async uncheckShowDeletedSwitch() {
    const isChecked = await this.showDeletedSwitch.isChecked();
    if (isChecked) {
      await this.showDeletedSwitch.click();
    }
  }

  /**
   * Selects the app language through the real header menu (simulating a user),
   * then asserts the switch actually applied via `<html lang>`. Call this once
   * after login so the app language is deterministic regardless of the test
   * user's profile language.
   */
  async selectLanguage(language: Language) {
    await this.menuButton.click();
    await this.menuLanguage.click();
    await this.languageMenu.select(language);
    await expect(this.page.locator('html')).toHaveAttribute('lang', HTML_LANG[language]);
  }

  async chooseBokmalLanguage() {
    await this.selectLanguage(Language.NB);
  }

  async expectedNumberOfActors(number: number) {
    await expect(this.VisibleActors).toHaveCount(number);
  }

  async expectActorToBeVisible(name: string) {
    await expect(this.VisibleActors.filter({ hasText: name })).toBeVisible();
  }

  async expectDeletedActorToBeVisible(name: string) {
    await expect(this.deletedActorOption(name)).toBeVisible();
  }

  async closePopups() {
    try {
      await this.page.waitForTimeout(50);
      await this.page.getByRole('button', { name: 'Close' }).click();
    } catch {
      /* element not present */
    }
    try {
      await this.page.waitForTimeout(50);
      await this.page.getByRole('button', { name: 'Lukk' }).click();
    } catch {
      /* element not present */
    }
  }
}
