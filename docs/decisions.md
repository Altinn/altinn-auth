# Decision log

**TL;DR**

- One row per decision that applies to the whole team and is not an ADR. Decisions about a single issue go on the issue; architecture and lasting trade-offs go in [docs/adr](adr/README.md).
- The agile coach adds rows after each meeting, batched in one pull request per sprint, as [ADR-0005](adr/0005-planning-and-flow.md) decides.
- The repository is public: a row says that a decision was made and where the details live, never details of a vulnerability, an incident with customer data, or anything that could not go in a public issue. The [data policy](ai/data-policy.md) applies.

| Date | Decision | Decided by | Link |
| --- | --- | --- | --- |
| 2026-10-19 | The working process is written by six working groups, one per part of the process, and decided at a joint meeting; the first proposal is replaced by what they land. | Both teams, at the workshop | [#4577](https://github.com/Altinn/altinn-auth/pull/4577) |
| 2026-10-28 | The working groups' process is taken to the joint decision meeting. The designers change the first draft on two points: no design task of its own, the designer is assigned to the frontend task together with the developer; and one design review by the designer, timed by the developer who opens the pull request. | The joint decision meeting | [ADR-0005](adr/0005-planning-and-flow.md), alternatives considered |
