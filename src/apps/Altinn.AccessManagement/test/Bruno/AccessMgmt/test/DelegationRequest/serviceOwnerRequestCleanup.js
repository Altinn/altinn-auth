// Cleanup for the service owner request suites, run before the first and after the last step.
// Requires inside a helper module resolve relative to this file, unlike requires in
// .bru scripts, which resolve from the collection root.
const axios = require("axios");
const tokenGenerator = require("../../TestToolsTokenGenerator.js");
const sharedtestdata = require("../../testdata/sharedtestdata.js");

// Creating a request returns the open draft or pending request between the same parties
// (#5214), one at a time. Earlier runs that never withdrew left a backlog of them, so the
// cleanup withdraws until creating returns a new draft, and then withdraws that draft too.
const maxRounds = 50;

async function serviceOwnerToken(orgNo, scopes) {
  return tokenGenerator.getToken({
    auth_org: sharedtestdata.serviceOwners.ttd.org,
    auth_orgNo: orgNo,
    auth_tokenType: sharedtestdata.authTokenType.enterprise,
    auth_scopes: scopes,
  });
}

// Withdraws every open request from `from` to `to` for a package or resource.
// type: "package" or "resource"; value: the package urn or resource id.
// orgNo: the service owner organization number the suite creates its requests with.
// Returns the number of requests withdrawn and the id of the last one.
async function withdrawOpenRequests({ type, from, to, value, orgNo }) {
  const baseUrl = `${bru.getEnvVar("baseUrl")}/accessmanagement/api/v1/serviceowner/delegationrequests`;
  const token = await serviceOwnerToken(orgNo, sharedtestdata.auth_scopes.serviceownerDelegationRequestWrite);
  const headers = { Authorization: `Bearer ${token}`, "Content-Type": "application/json", Accept: "application/json" };

  for (let round = 1; round <= maxRounds; round++) {
    let created;
    try {
      created = await axios.post(`${baseUrl}/${type}`, { from, to, [type]: value }, { headers });
      await axios.put(`${baseUrl}/${created.data.id}/withdraw`, null, { headers });
    } catch (error) {
      throw new Error(`Cleanup of ${type} requests failed in round ${round}: ${error.response?.status} ${JSON.stringify(error.response?.data)}`);
    }

    if (created.data.status === "Draft") {
      return { withdrawn: round, lastRequestId: created.data.id };
    }
  }

  throw new Error(`Cleanup of ${type} requests still found open requests after ${maxRounds} rounds`);
}

// Mints a read token for the service owner and stores it as the collection bearer token,
// so the cleanup step can read the status of the last withdrawn request.
async function loginAsServiceOwnerReader(orgNo) {
  bru.setVar("bearerToken", await serviceOwnerToken(orgNo, sharedtestdata.auth_scopes.serviceownerDelegationRequestRead));
}

module.exports = { withdrawOpenRequests, loginAsServiceOwnerReader };
