// Cleanup for the service owner request scenarios in AccPkg_Serviceowner_API and
// Resource_serviceOwner_API, run by their GIVEN and CLEANUP steps.
// Requires inside a helper module resolve relative to this file, unlike requires in
// .bru scripts, which resolve from the collection root.
const axios = require("axios");
const tokenGenerator = require("../../TestToolsTokenGenerator.js");
const sharedtestdata = require("../../testdata/sharedtestdata.js");

// Creating a request returns the open draft or pending request between the same parties
// (#5214), one at a time. Earlier runs that never withdrew left a backlog of them, so the
// cleanup withdraws until creating returns a new draft, and then withdraws that draft too.
const maxRounds = 50;

// Withdraws every open request from `from` to `to` for a package or resource.
// request: { type: "package" | "resource", from, to, value } with party urns and the
// package urn or resource id. serviceOwner: { org, orgno } the requests were created as.
// Returns the number of requests withdrawn and the id of the last one.
async function withdrawOpenRequests(request, serviceOwner) {
  const baseUrl = `${bru.getEnvVar("baseUrl")}/accessmanagement/api/v1/serviceowner/delegationrequests`;
  const token = await tokenGenerator.getToken({
    auth_org: serviceOwner.org,
    auth_orgNo: serviceOwner.orgno,
    auth_tokenType: sharedtestdata.authTokenType.enterprise,
    auth_scopes: sharedtestdata.auth_scopes.serviceownerDelegationRequestWrite,
  });
  const headers = { Authorization: `Bearer ${token}`, "Content-Type": "application/json", Accept: "application/json" };
  const body = { from: request.from, to: request.to, [request.type]: request.value };

  for (let round = 1; round <= maxRounds; round++) {
    let created;
    try {
      created = await axios.post(`${baseUrl}/${request.type}`, body, { headers });
      await axios.put(`${baseUrl}/${created.data.id}/withdraw`, null, { headers });
    } catch (error) {
      throw new Error(`Cleanup of ${request.type} requests failed in round ${round}: ${error.response?.status} ${JSON.stringify(error.response?.data)}`);
    }

    if (created.data.status === "Draft") {
      return { withdrawn: round, lastRequestId: created.data.id };
    }
  }

  throw new Error(`Cleanup of ${request.type} requests still found open requests after ${maxRounds} rounds`);
}

module.exports = { withdrawOpenRequests };
