// Shared helpers for the AuditInfo scenarios.
// Requires inside a helper module resolve relative to this file, unlike requires in
// .bru scripts, which resolve from the collection root.
const tokenGenerator = require("../../../../TestToolsTokenGenerator.js");
const sharedtestdata = require("../../../../testdata/sharedtestdata.js");

function env() {
  return bru.getEnvVar("tokenEnv");
}

// Private persons: delegator, receiver and outsider, plus the delegator's app instance and a resource.
function people() {
  return require(`../../../../testdata/enduser-connections-users-rights/${env()}.js`);
}

// Organisations, all with a daily manager who can log in.
function orgs() {
  const tiger = require(`../../../../testdata/systemuser-clientdelegation/${env()}.js`).REGN_ULASTELIG_RETTFERDIG_TIGER;
  return {
    // Gives a package to receiver.
    giver: tiger,
    // Receives the package; its daily manager holds it through the key role.
    receiver: tiger.client_rightholderOrg1,
    // Main unit with a subunit; gives a package to giver.
    mainUnit: tiger.client_USENSUELL_UVIRKSOM_TIGER,
    // A package both giver and mainUnit can give.
    package: tiger.client_rightholderOrg1.directPackageToDelegate,
  };
}

// Mints a personal token for a persona and stores it as the collection bearer token.
async function loginAs(person) {
  const token = await tokenGenerator.getToken({
    auth_userId: person.userId,
    auth_partyId: person.partyId,
    auth_partyUuid: person.partyUuid,
    auth_ssn: person.pid,
    auth_tokenType: sharedtestdata.authTokenType.personal,
    auth_scopes: sharedtestdata.auth_scopes.portalEnduser,
  });
  bru.setVar("bearerToken", token);
}

// Returns the permissions on the package with this short name, or [] when it is not listed.
function packagePermissions(body, packageName) {
  const urn = `urn:altinn:accesspackage:${packageName}`;
  const entry = (body?.data || []).find(p => p.package?.urn === urn);
  return entry ? entry.permissions : [];
}

// Returns the first permission whose reason includes the given name, such as direct, keyrole or parent.
function withReason(permissions, reason) {
  return permissions.find(p => (p.reason?.items || []).some(i => i.name === reason));
}

module.exports = { people, orgs, loginAs, packagePermissions, withReason };
