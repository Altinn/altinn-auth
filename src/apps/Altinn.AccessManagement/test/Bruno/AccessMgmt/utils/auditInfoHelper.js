// Assertions for auditInfo on permissions in the enduser connections endpoints (#3983).
// auditInfo is filled in only for direct assignments and delegations, and only while the
// feature flag AccessManagement.Enduser.ConnectionsChangeInfo is on. Access through roles
// and packages has auditInfo null.

const FLAG_HINT = "auditInfo is null: check that the feature flag AccessManagement.Enduser.ConnectionsChangeInfo is on";

// The only fields lastModifiedBy may carry. No person numbers, dates of birth or other identifiers.
const AUDIT_ENTITY_FIELDS = ["id", "name", "type", "variant"];

/**
 * Asserts that a permission carries who last changed it and when.
 * @param {object} permission A permission from the response.
 * @param {object} expected
 * @param {string} expected.performerId Party uuid of the person who made the change.
 * @param {string} [expected.performerName] Part of the performer's name, matched case-insensitively.
 * @param {number} [expected.maxAgeMinutes] When set, lastModified must be at most this old.
 */
function expectAuditInfo(permission, expected) {
  const auditInfo = permission.auditInfo;
  expect(auditInfo, FLAG_HINT).to.be.an("object");

  const lastModified = new Date(auditInfo.lastModified);
  expect(isNaN(lastModified.getTime()), `lastModified is not a date: ${auditInfo.lastModified}`).to.equal(false);
  expect(lastModified.getTime(), "lastModified is in the future").to.be.at.most(Date.now() + 60 * 1000);
  if (expected.maxAgeMinutes) {
    const ageMinutes = (Date.now() - lastModified.getTime()) / 60000;
    expect(ageMinutes, `lastModified ${auditInfo.lastModified} is older than ${expected.maxAgeMinutes} minutes`)
      .to.be.at.most(expected.maxAgeMinutes);
  }

  const by = auditInfo.lastModifiedBy;
  expect(by, "lastModifiedBy is missing").to.be.an("object");
  expect(Object.keys(by), "lastModifiedBy must only carry id, name, type and variant")
    .to.have.members(AUDIT_ENTITY_FIELDS);
  expect(by.id.toLowerCase(), "lastModifiedBy is not the person who made the change")
    .to.equal(expected.performerId.toLowerCase());
  expect(by.type).to.equal("Person");
  expect(by.variant).to.equal("Person");
  expect(by.name).to.be.a("string").that.is.not.empty;
  if (expected.performerName) {
    expect(by.name.toLowerCase()).to.include(expected.performerName.toLowerCase());
  }
}

/**
 * Asserts that a permission carries no auditInfo, as for access through roles and packages.
 * @param {object} permission A permission from the response.
 */
function expectNoAuditInfo(permission) {
  expect(permission.auditInfo ?? null, `expected auditInfo null, got ${JSON.stringify(permission.auditInfo)}`)
    .to.equal(null);
}

/**
 * Returns the auditInfo an earlier step saved in a runtime variable, for comparing with.
 * @param {string} name The runtime variable.
 */
function savedAuditInfo(name) {
  const saved = bru.getVar(name);
  expect(saved, `no auditInfo saved in ${name}: the step that should save it found none`).to.be.a("string");
  return JSON.parse(saved);
}

module.exports = { expectAuditInfo, expectNoAuditInfo, savedAuditInfo };
