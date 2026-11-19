# English application experience

All newly generated interface and bot content uses English: navigation, forms, notifications, menus, guidance, report summaries, draft requests, consent notices, authorization previews and acknowledgements.

## Commands

- topics: browse ten community topics and fifty questions.
- garbage / recycling: begin a missed-collection report.
- confirm / restart: confirm or restart intake.
- human: request human review.
- privacy / accept data / decline data / revoke data: review and decide on the data notice.
- authorize draft: request an exact draft preview in the guided inbox test.
- authorize send UUID / reject send UUID / revoke send UUID: decide on that exact offer.

These remain deterministic commands, not general natural-language understanding. Previously supported Spanish aliases remain accepted for compatibility; the app responds in English.

## Data integrity

Database topic keys remain unchanged. English guidance is imported as new source revisions through the existing audited API. Superseded Spanish revisions and historical messages remain unchanged, including their hashes and citations. Never translate an already accepted draft in place.

The English notice has version local-test-en-2026-11-19. Its different hash requires a new acceptance before guided capture continues. Existing Spanish acknowledgements are not rewritten and cannot bypass the dispatch check against the current fixed text.

The two collection source templates are translated too. A source that was pending review remains pending; translating it does not grant initial approval. New collection drafts without approved evidence still explain that limitation and enter human review, in English.

## Deployment

These changes and data imports apply to the local workspace and local database. A remote deployment requires deploying the updated application and explicitly importing the English revisions into that environment. No remote credentials or database changes are inferred from local success.
