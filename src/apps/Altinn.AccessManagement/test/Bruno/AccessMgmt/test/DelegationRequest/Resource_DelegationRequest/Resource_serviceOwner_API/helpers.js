// Shared helpers for the service owner resource request scenarios.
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

// The service owner the requests are created as: ttd, which owns the requested resource.
// The suite has always sent digdir's organization number with ttd's org code.
const serviceOwner = { org: sharedtestdata.serviceOwners.ttd.org, orgno: sharedtestdata.serviceOwners.digdir.orgno };

// A service owner that owns neither of the resources the validation scenario requests.
const otherServiceOwner = sharedtestdata.serviceOwners.digdir;

const personUrn = (pid) => `urn:altinn:person:identifier-no:${pid}`;
const orgUrn = (orgno) => `urn:altinn:organization:identifier-no:${orgno}`;

// Seed data for the environment the run targets, and the request each scenario makes.
// `from` is the party asked to grant access and `to` the party that would receive it.
function td() {
  const data = require(`../../../../testdata/be-om-tilgang/${bru.getEnvVar("tokenEnv")}.js`);
  const person = data.Bot_person_serviceowner;
  const resourceRequest = (resource) => ({
    type: "resource",
    from: personUrn(person.pid),
    to: orgUrn(data.Bot_Org_for_serviceowner.org_no),
    value: resource,
  });
  return {
    person,
    resources: data.resource_to_delegate,
    // 01_RequestConfirmedByRequester: the person is asked to grant an organization a resource.
    confirmedRequest: resourceRequest(data.resource_to_delegate.resource_id_privatperson),
    // 02_ResourceRequestValidation: the same parties, for resources digdir does not own.
    skatteetatenResourceRequest: resourceRequest(data.resource_to_delegate.skattetaten_ressurs),
    maskinportenResourceRequest: resourceRequest(data.resource_to_delegate.maskinporten_ressurs),
  };
}

// Sets the request body variables the create steps send.
function useRequest(request) {
  bru.setVar("requestFrom", request.from);
  bru.setVar("requestTo", request.to);
  bru.setVar("requestResource", request.value);
}

// Mints an enterprise (Maskinporten) token and stores it as the collection bearer token.
// Defaults to the service owner the requests are created as.
async function loginAsServiceOwner(authScopes, owner = serviceOwner) {
  const token = await tokenGenerator.getToken({
    auth_org: owner.org,
    auth_orgNo: owner.orgno,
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

module.exports = { td, useRequest, loginAsServiceOwner, loginAsPerson, withdrawOpenRequests, scopes, otherServiceOwner };
