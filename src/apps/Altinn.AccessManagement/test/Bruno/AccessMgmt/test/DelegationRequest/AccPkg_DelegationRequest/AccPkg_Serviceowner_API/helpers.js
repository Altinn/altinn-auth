// Shared helpers for the service owner package request scenarios.
// Requires inside a helper module resolve relative to this file, unlike requires in
// .bru scripts, which resolve from the collection root.
const tokenGenerator = require("../../../../TestToolsTokenGenerator.js");
const sharedtestdata = require("../../../../testdata/sharedtestdata.js");
const cleanup = require("../../serviceOwnerRequestCleanup.js");

const scopes = {
  delegationRequestsWrite: sharedtestdata.auth_scopes.serviceownerDelegationRequestWrite,
  delegationRequestsRead: sharedtestdata.auth_scopes.serviceownerDelegationRequestRead,
  enduserRequestsWrite: sharedtestdata.auth_scopes.sluttbrukerdelegationrequestwrite,
};

// The service owner every request in this suite is created as.
const serviceOwner = sharedtestdata.serviceOwners.ttd;

const personUrn = (pid) => `urn:altinn:person:identifier-no:${pid}`;
const orgUrn = (orgno) => `urn:altinn:organization:identifier-no:${orgno}`;

// Seed data for the environment the run targets, and the request each scenario makes.
// `from` is the party asked to grant access and `to` the party that would receive it.
function td() {
  const data = require(`../../../../testdata/be-om-tilgang/${bru.getEnvVar("tokenEnv")}.js`);
  const person = data.Bot_person_serviceowner;
  return {
    person,
    packages: data.package_to_delegate,
    // 01_RequestConfirmedByRequester: the person is asked to grant an organization a package.
    confirmedRequest: {
      type: "package",
      from: personUrn(person.pid),
      to: orgUrn(data.Bot_package_Org.org_no),
      value: data.package_to_delegate.package_id_virksomhet,
    },
    // 02_RequestWithdrawnByServiceOwner: an organization is asked to grant the person a package.
    withdrawnRequest: {
      type: "package",
      from: orgUrn(data.Bot_Org_2.org_no),
      to: personUrn(person.pid),
      value: data.package_to_delegate.package_id_privatperson,
    },
    // 03_PackageRequestValidation: an organization is asked to grant another organization
    // the Hovedadministrator package, which cannot be assigned to an organization.
    mainAdministratorRequest: {
      type: "package",
      from: orgUrn(data.Bot_Org_2.org_no),
      to: orgUrn(data.Bot_package_Org.org_no),
      value: data.package_to_delegate.hadm,
    },
  };
}

// Sets the request body variables the create steps send.
function useRequest(request) {
  bru.setVar("requestFrom", request.from);
  bru.setVar("requestTo", request.to);
  bru.setVar("requestPackage", request.value);
}

// Mints an enterprise (Maskinporten) token for the service owner and stores it as the
// collection bearer token.
async function loginAsServiceOwner(authScopes) {
  const token = await tokenGenerator.getToken({
    auth_org: serviceOwner.org,
    auth_orgNo: serviceOwner.orgno,
    auth_tokenType: sharedtestdata.authTokenType.enterprise,
    auth_scopes: authScopes,
  });
  bru.setVar("bearerToken", token);
}

// Mints a personal token for the person and stores it as the collection bearer token.
async function loginAsPerson(person, authScopes) {
  const token = await tokenGenerator.getToken({
    auth_userId: person.userid,
    auth_partyId: person.partyid,
    auth_partyUuid: person.partyuuid,
    auth_ssn: person.pid,
    auth_tokenType: sharedtestdata.authTokenType.personal,
    auth_scopes: authScopes,
  });
  bru.setVar("bearerToken", token);
}

// Withdraws every open request the scenario's parties have, so the scenario starts and
// ends with none.
async function withdrawOpenRequests(request) {
  return cleanup.withdrawOpenRequests(request, serviceOwner);
}

module.exports = { td, useRequest, loginAsServiceOwner, loginAsPerson, withdrawOpenRequests, scopes };
