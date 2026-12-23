// Shared pre-request helpers for the AccessList scenarios.
// Requires inside a helper module resolve relative to this file, unlike requires in
// .bru scripts, which resolve from the collection root.
const tokenGenerator = require("../../../../TestToolsTokenGenerator.js");
const sharedtestdata = require("../../../../testdata/sharedtestdata.js");

// Returns the seed data for the environment the run targets.
function testdata() {
  return require(`../../../../testdata/accesslist-delegation/${bru.getEnvVar("tokenEnv")}.js`);
}

// Mints a personal token for the daglig leder of an organization and stores it as the
// collection bearer token.
async function loginAsDagl(organization) {
  const dagl = organization.dagl;
  const token = await tokenGenerator.getToken({
    auth_userId: dagl.userid,
    auth_partyId: dagl.partyid,
    auth_partyUuid: dagl.partyuuid,
    auth_ssn: dagl.pid,
    auth_tokenType: sharedtestdata.authTokenType.personal,
    auth_scopes: sharedtestdata.auth_scopes.portalEnduser,
  });
  bru.setVar("bearerToken", token);
}

// Returns the delegation check entry for an action, such as "read". The response carries
// the resource and a list of rights, each with result and reasonCodes.
function rightFor(body, action) {
  return ((body && body.rights) || []).find(r => r.right.action.value === action);
}

module.exports = { loginAsDagl, rightFor, testdata };
