# Decision Log — Forum Platform (Engineering Thesis)

A running record of design decisions and the reasoning behind them. Add a new entry whenever a meaningful choice is made or revised — this becomes the backbone of the thesis's methodology/design chapter.

---

## Scope & Constraints

- **Timeline**: 2-3 months, solo developer, engineering thesis (CS).
- **Expert badges**: excluded from MVP. Tag infrastructure (post/subforum tags) is kept in the data model so this could be added later without a schema rewrite.
- **Thread pin/lock**: out of scope for MVP.
- **Freemium limits (VIP vs. free tier)**: not implemented now. Only a basic rate-limiting mechanism is built in from the start (protects against runaway costs during development); tiering is a config change later, not an architecture change.
- **Email verification & password reset**: deferred to the end of the project (post-core-features), possibly cut entirely if time runs out. Not central to the thesis's technical contribution.

## Architecture

- **Modular monolith**, not microservices — one deployable unit, organized into modules (`Forum`, `Reputation`, `Social`, `Search`), each with its own Postgres **schema** (`forum.*`, `reputation.*`, `social.*`) to make the module boundary real, not just a folder convention.
- **Multi-project .NET solution**: separate class libraries for `Domain`, `Application`, `Infrastructure`, plus a `WebApi` project. Project references enforce dependency direction at compile time (e.g., `Domain` cannot reference `Infrastructure`).
- **Minimal APIs**, not MVC controllers — lighter for CQRS-shaped endpoints (deserialize → send MediatR command/query → return result); one `Map*Endpoints()` extension method per module.
- **Path to microservices** (documented as future work, optionally prototyped for one module): keep a shared Postgres instance but give each future service its **own DB role/user** with grants limited to its own schema, so separation is enforced by the database, not convention. Communicate via RabbitMQ instead of in-process MediatR notifications. The natural first candidate to actually extract: the **Scoring module**, since it's already asynchronous.

## CQRS

- **"CQRS-lite" via MediatR** — one `Command`/`Query` + handler per operation. No event sourcing, no separate read database (would contradict the single-database constraint).
- Read side may use lean, hand-written SQL (e.g., via Dapper) for anything awkward in LINQ — notably the hybrid full-text + pgvector search query.
- Eventual consistency is already a natural fit: since merit scoring is asynchronous, a query right after posting a comment can legitimately return `final_score = null`. This is a real (not contrived) example worth using in the thesis to justify the CQRS framing.

## Domain-Driven Design

- **Tactical DDD only** — aggregates with behavior/invariants. No repository interfaces (EF Core's `DbContext` already fills that role for a single, non-swappable database). No formal domain-event/interceptor machinery — decoupling between modules is done via `IMediator.Publish(...)` called directly from command handlers.
- **Aggregate boundaries**:
  - `User` — root for identity/reputation; `TotalReputation` and `MeritIndicator` are only mutated through domain methods, never set directly.
  - `Subforum` — root; enforces status transition rules (`Pending → Approved/Rejected`, no going backwards).
  - `Thread` — root for the opening post (title, body, embedding, score). Does **not** include Comments — kept deliberately small to avoid loading large object graphs to enforce invariants.
  - `Comment` — separate root, references `ThreadId`/`ParentCommentId` rather than being a child of the Thread aggregate. Depth invariant (max 2 levels) enforced by loading only the parent comment and checking `parent.Depth < 1`.
  - `Vote` — separate root; one vote per (voter, content) pair; changing a vote goes through a `ChangeVote(...)` method, not delete+reinsert.
  - `MeritAssessment` — not an aggregate root; produced by the scoring pipeline and attached to a `Comment`/`Thread`.

## Reputation & Voting

- **Total reputation is cumulative and monotonic** — never decays from inactivity. An inactive user keeps their reputation and vote weight.
- **Merit indicator** is a rolling average of the user's last N scored posts; freezes (does not decrease) when the user is inactive.
- **Content quality score** combines AI merit score and community votes, weighted by vote count so far:
  `final_score = α * ai_merit_score + (1-α) * community_score`, where `α` decreases as more votes accumulate (trust AI more early, community more later).
- **Community score** uses a Bayesian/Wilson-style average (not a raw up/down ratio) to avoid unreliable scores from posts with very few votes.
- **Vote weight** scales logarithmically with voter reputation, with a hard cap, to prevent high-reputation users from disproportionately dominating scores.
- **Votes are changeable** (like Reddit). Vote weight is **snapshotted at time of cast/update**, not retroactively recalculated when the voter's own reputation changes later — an explicit simplifying assumption worth stating in the thesis.

## Merit Assessment Pipeline

- **Assessment is asynchronous**, triggered once after a post/comment is submitted (not real-time while typing) — runs via a Hangfire background job.
- **Heuristic scoring** (always computed) combines: length (log-capped, not linear), source/link presence (capped count), structural markers (paragraphs, lists, code blocks), and a spam/low-effort penalty (all-caps ratio, repeated characters, very short content).
- **No separate "LLM score" stored** — the LLM, when invoked, produces the final verdict for that post; it does not sit alongside the heuristic as a second permanent score. Record shape: `heuristic_score` (always present), `llm_verdict` (nullable), `final_score` (= `llm_verdict` if present, else `heuristic_score`), `status` (`Pending` / `HeuristicOnly` / `EscalatedToLlm` / `Completed` / `Failed`).
- **LLM escalation triggers** (any one fires escalation):
  1. Heuristic score falls in a mid-confidence band.
  2. Sub-scores conflict sharply (e.g., long but unstructured).
  3. Content contains a code block or math notation — overrides even a confident heuristic score, since heuristics systematically underrate short, correct technical answers.
- **LLM output uses anchored discrete levels (1–5 with descriptions)**, not a raw 0–100 number — more consistent/reproducible than free-form numeric ratings. Mapped to the same 0–1 internal scale as the heuristic score.
- **LLM's job is semantic judgment** (coherence, relevance, whether a source actually supports the claim) — explicitly *not* re-checking length/structure/link-presence, which heuristics already cover. Heuristic sub-scores are passed into the prompt as context.
- **Model**: Claude Haiku 4.5 — appropriate size/cost for a short classification-style task. Temperature 0, structured/JSON output, short one-sentence justification stored alongside the verdict (useful for user-facing "why was this scored" and for thesis examples).
- **Cost control**: Batch API (~50% discount) — fits naturally since scoring is already asynchronous. Prompt caching evaluated and **not used** for this specific prompt — the scoring system prompt is well below the minimum token threshold for caching to engage on Haiku.

## Search & Duplicate Detection

- **pgvector** (HNSW index) inside the existing Postgres instance — avoids standing up a separate vector database.
- **Hybrid search**: Postgres full-text (`tsvector`) combined with vector similarity (e.g., reciprocal rank fusion).
- Same hybrid query powers both global search and "does a similar thread already exist" suggestions on thread creation (high threshold, soft nudge, not a hard block) — no LLM call needed for either.
- **Embeddings**: API-based (not a local/self-hosted model), to keep the stack pure .NET without a Python sidecar.

## Sorting

- **Quality** → `final_score`. **Freshness** → `created_at DESC`. **Activity** → `last_activity_at` / `comment_count`, updated when a new comment is added (avoids `COUNT()` at query time). **Expertise** → author's `total_reputation` (no separate column needed since expert badges are excluded).

## Frontend

- **React** (over Angular) — faster to move solo within the timeline, larger ecosystem for the specific pieces needed (rich text editor, virtualized comment lists).
- **TanStack Query** for server state (caching, refetching, optimistic vote updates) instead of a global store; plain `useState` for local UI state. No Redux/Zustand planned.

## Validation & API Conventions

- **FluentValidation**, wired into the MediatR pipeline via a `ValidationBehavior<TRequest, TResponse>` — every command validated automatically before its handler runs.
- **`ProblemDetails`** (built into ASP.NET Core) as the standard shape for all error responses.

## Auth & Secrets

- **JWT-based auth**, paired with ASP.NET Identity.
- **Token storage: `localStorage`** — simplest option, chosen deliberately for a thesis project without real financial/PII stakes. Known trade-off (XSS exposure vs. httpOnly cookies) to be noted explicitly as a scoped limitation in the write-up, not treated as an oversight.
- **Secrets**: `dotnet user-secrets` for local development (keeps API keys out of `appsettings.json` and git); environment variables on the VPS in production.

## Testing

- **Unit tests only** (xUnit) — focused on aggregate invariants (comment depth, vote uniqueness/change, reputation-delta application) and the heuristic scorer, since those are pure logic. No integration tests / Testcontainers planned given the timeline.

## Evaluation (Thesis Requirement)

- Collect a labeled sample (~50–150 posts), rated by the author (and ideally 1–2 others) on the same 5-level rubric used by the LLM, for inter-rater comparability.
- Report correlation (e.g., Spearman, or weighted Cohen's kappa given matching categorical scales) between human labels and: (a) heuristic-only score, (b) hybrid final score — shows whether the LLM step actually improves alignment with human judgment.
- Report the heuristic/LLM-escalation split (e.g., "X% resolved by heuristics alone, Y% escalated") as a concrete efficiency metric for the hybrid design.
- Include a small targeted test set for the "short but correct technical answer" case specifically, to verify escalation trigger #3 works as intended.
- Optional: score a subset of posts twice through the LLM to report self-consistency, alongside accuracy against human labels.

## Infrastructure & Hosting

- **Local development**: Docker Compose with the `pgvector/pgvector:pg16` image — primary environment for the entire build (no cost, fast iteration, production-like parity).
- **Hosting for defense/demo**: decided close to the date. Cheap VPS (Hetzner/DigitalOcean, ~$5/month) preferred over AWS — AWS's free-tier structure changed in mid-2025 and its complexity (NAT gateways, orphaned volumes, IAM) carries more risk of accidental cost/complexity than it's worth for this project's needs. Oracle Cloud "Always Free" is a genuine no-cost alternative but has recently had its limits reduced with inconsistent enforcement — usable for a short demo window, not fully trusted for long-term dependency.
- **Logging**: Serilog, structured logging, set up early — useful for debugging the async scoring pipeline and for thesis screenshots/traces.

---

## Deferred / Cut Features (candidates for "Future Work" chapter)

- Expert badges (per-tag reputation)
- Thread pin/lock
- VIP/free usage tiers (beyond basic rate limiting)
- Email verification, password reset
- Full microservices extraction (only the Scoring module may be prototyped as a proof of concept)
- Prompt caching for merit assessment (not applicable at current prompt size)

#############################################################################################

### UPDATE AFTER ADDING FORUM MODULE:

## Additions — Forum module session

- **`User` is the one exception to the `AggregateRoot<TId>` base class.** It must
  inherit from `IdentityUser<Guid>` for ASP.NET Identity integration, and C#
  doesn't support inheriting from two classes. Resolved via an `IAggregateRoot`
  interface (soft-delete + concurrency contract) that `AggregateRoot<TId>`
  implements for every other aggregate, while `User` implements it directly
  alongside `IdentityUser<Guid>`. Small, one-time duplication of the interface's
  members on `User`, in exchange for every other aggregate getting the
  implementation for free.

- **Optimistic concurrency uses Postgres's native `xmin` system column**, not
  the SQL-Server-style `[Timestamp]`/`byte[]` pattern:
  `builder.Property<uint>("xmin").HasColumnType("xid").IsRowVersion();`.
  The Npgsql-specific `UseXminAsConcurrencyToken()` helper was considered and
  rejected — obsoleted starting EF Core 7 / Npgsql provider 7 in favor of this
  explicit shadow-property mapping. `xmin` already exists on every Postgres
  table; no column is created or migrated for it.

- **Cross-module references are plain, unconstrained `Guid`s — no foreign key.**
  E.g. `Thread.AuthorId`/`Comment.AuthorId` reference a user by Id only; the
  Forum schema never gets a real FK into the Users schema. Same-module
  references (e.g. `Thread.SubforumId` → `Subforum`) do get real FKs, since
  enforcing that relationally costs nothing when both live in the same schema.
  This is the concrete mechanism — not just a naming convention — that keeps
  modules extractable later.

- **Author/creator identity is always derived from JWT claims, never trusted
  from the request body.** Command records (`CreateThreadCommand`, etc.) take
  an `AuthorId`, but the HTTP-facing request DTOs (`CreateThreadRequest`) don't
  include one — endpoints populate it server-side via
  `ClaimsPrincipal.GetUserId()`, reading the `NameIdentifier` claim embedded
  in the token at login/register time.

- **Identity's built-in password policy is configured once, in
  `Users.Infrastructure/DependencyInjection.cs`, rather than left at its
  strict defaults while FluentValidation enforces a separate, looser rule.**
  Two independent validation layers (FluentValidation on the command, Identity
  on `CreateAsync`) can silently disagree if only one is configured — hit this
  directly during registration testing (FluentValidation passed an 8-char
  password with no special character; `UserManager.CreateAsync` rejected it
  per Identity's default complexity rules). Resolved by explicitly setting
  `options.Password.*` to match the FluentValidation rule, so there's one
  effective standard even though two mechanisms check it.

- **Subforum.Status stored as text (`HasConversion<string>()`), not int.**
  Avoids the failure mode where reordering/inserting a new `SubforumStatus`
  enum value later silently reinterprets existing rows' meaning.

  ## Known coupling shortcuts (flagged for hardening before any module extraction)

- `Reputation.Application` references `Users.Infrastructure` directly (reads
  `User.TotalReputation` for vote-weight calculation) and `Forum.Infrastructure`
  directly (writes `Thread`/`Comment.FinalScore` after recompute). Both are
  deliberate shortcuts for development velocity — the correct long-term shape
  is either a cached reputation snapshot + published domain events, or (for
  the Forum extraction scenario specifically) Forum owning its own FinalScore
  recompute, triggered by a `VoteCast`/`AssessmentCompleted` event from
  Reputation rather than Reputation writing into Forum's schema directly.

  - **Reputation is derived from votes:** an author's TotalReputation equals the
  sum of SignedWeight (±WeightAtCast) over all current votes on their content.
  A new vote adds its signed weight; changing a vote adds (new - old), which
  keeps the sum exact and prevents farming by re-voting. Self-votes are rejected.
- **QualityIndicator** (rolling quality of a user's recent work) is the average
  FinalScore of the author's last 20 posts across threads and comments. It is
  recomputed only when one of those posts is scored or voted on, so it freezes
  naturally while the author is inactive.
- Known coupling shortcuts, extended: Reputation.Application also writes
  User.TotalReputation / QualityIndicator (AuthorStandingService) and reads
  Forum post scores directly. The user update retries on xmin concurrency
  conflicts; the vote row and the reputation update are separate transactions.

  - **Sorting** is a `sort` query parameter (`Quality`, `Freshness`, `Activity`,
  `Expertise`) on the thread-list and thread-detail endpoints, with a fixed
  tie-breaker chain ending in Id so equal scores order deterministically.
  Thread activity = LastActivityAt; top-level comment activity = its newest
  reply. Expertise = the author's current TotalReputation. Ordering is done in
  memory for now (no pagination yet); when pagination is added, Expertise needs
  either a cross-schema SQL join (Dapper) or a denormalized author-reputation column.

  - **Embeddings:** Voyage AI (`voyage-4`, 1024 dimensions) via its HTTP API; Anthropic
  has no embedding model and its docs point to Voyage. 1024 is the model default and
  stays under pgvector's 2000-dimension limit for HNSW indexes. Vectors are normalized,
  so the HNSW index uses cosine distance. Content is sent to a third-party API.
- **Storage (changes the earlier plan):** embeddings live in their own table
  (forum.ContentEmbeddings, one row per thread/comment, with the model name) instead
  of columns on Thread/Comment. Reason: writing a vector onto a thread row would change
  its xmin and could fail a concurrent comment post; it also keeps the domain free of the
  pgvector type. Switching models means a migration plus a re-embed.
- **Generation:** a Hangfire job embeds each new thread/comment, and a recurring sweep
  (every 10 minutes) embeds anything missing, which covers backfill and retries. With no
  API key configured, both quietly do nothing.

  - **Search:** threads are found by combining two ranked lists with reciprocal rank
  fusion (k = 60): semantic candidates (cosine similarity on voyage-4 vectors, floor
  0.30) and keyword candidates (Postgres full-text, `simple` config so it is
  language-agnostic, websearch syntax). Implemented as two LINQ queries fused in code
  rather than one hand-written SQL query; semantic queries join to Threads so
  soft-deleted content is never returned. If the embedding service is unavailable,
  search falls back to keywords only.
- **Duplicate detection** (changes the earlier plan): uses only the semantic half,
  with a similarity threshold of 0.75 (a guess to tune), because a duplicate must be
  close in meaning and keyword overlap mostly surfaces threads sharing common words.
  It is a soft hint while writing a thread, debounced, and never blocks posting.
- Search endpoints require authentication because each call costs one embedding request.
  Search covers threads only for now; comments are embedded already.

## Project review, December 2026

- **The decision log lives in the repository** (`docs/DECISIONS.md`) and changes in the same
  pull request as the code it describes. Reason: the copy outside the repository had fallen
  behind and was nearly lost together with a chat history.
- **Integration tests are allowed (changes the earlier "unit tests only" decision).** A few
  tests run the real API against a real PostgreSQL database in Docker. Reason: running the app
  showed failures with simultaneous comments and votes, which unit tests cannot detect.
- **Order of work:** correct the core, complete and deploy the basic forum, then AI scoring,
  then a small Social module (follows and notifications).
- **Dropped:** private messages, online status, nickname colours, live updates and the
  microservice prototype. They add work without making the core stronger.
- **One score formula (replaces the alpha blend with a Bayesian community score).**
  `final = (10 * automatic + weighted upvotes) / (10 + weighted upvotes + weighted downvotes)`.
  The old community score started at 0.5, so the first votes pulled every post towards 0.5: a
  post at 0.287 rose to 0.310 after three downvotes, and an upvote could lower a very good post.
  The automatic score is now the Bayesian prior itself. Consequence: influence depends on summed
  vote weight and not on the number of votes, so two votes at the maximum weight of 5 count as
  much as the automatic score.
- **Counters and scores are changed by the database, not loaded, changed and saved.**
  `CommentCount`, `TotalReputation`, `FinalScore` and `QualityIndicator` are written with
  `ExecuteUpdateAsync`. Before this, 8 simultaneous comments lost 6 of them, because every
  comment also saved the thread and all but one failed the `xmin` check.
  - `CommentCount` and `TotalReputation` are added to in one SQL statement.
  - `FinalScore` and `QualityIndicator` are calculated from other rows. A PostgreSQL advisory
    lock per post or author makes those calculations take turns, so the last one sees all votes.
  - `xmin` stays where rejecting a stale change is right: changing a vote and moderating a subforum.
  - Cost: the matching methods on the `Thread`, `Comment` and `User` entities are gone. These
    values are derived data, and the rules that produce them are in the Reputation domain.
  - Known limit: a vote and the author's reputation are saved in two transactions, because they
    belong to two modules. A crash between them would lose that reputation change.
- **The Forum tables are in the `forum` schema.** That was always the design, and Users and
  Reputation already had their own schemas, but `ForumDbContext` never set one, so its tables
  were in `public`. The migration moves the tables with their data.
