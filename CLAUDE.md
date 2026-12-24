# ForumPlatform

Engineering thesis: a discussion forum with automatic post scoring, reputation-weighted votes
and search by meaning. The author must be able to explain every part of it at the defence.

## Commands

Run from the repository root.

- Build: `dotnet build ForumPlatform.slnx`
- Test: `dotnet test ForumPlatform.Tests` (needs Docker, or `TEST_POSTGRES` set to a server connection string)
- Unit tests only: `dotnet test ForumPlatform.Tests --filter "FullyQualifiedName~Unit"`
- Frontend, from `Frontend/`: `npm run lint`, `npm run build`
- New migration: `dotnet ef migrations add <Name> --context <User|Forum|Reputation>DbContext --project ForumPlatform.<Module>.Infrastructure --startup-project ForumPlatform.API`

## Module rules

- Modules: Users, Forum, Reputation (Social is on the `feature/social` branch). Each has Domain, Application and Infrastructure projects.
- A Domain project references only `ForumPlatform.Shared`.
- Refer to another module's data by plain `Guid`, never by foreign key.
- Do not add new references between modules' Application or Infrastructure projects. The existing ones are listed in `docs/DECISIONS.md`.
- Take the current user from the token (`GetUserId()`), never from the request body.
- File names are case-sensitive on the server. Imports must match them exactly.

## Working agreement

- Write routine code in full. For scoring, reputation and domain rules, explain the options first, then draft the code with the author.
- Do not write finished thesis chapters. Give outlines, feedback and explanations.
- One branch and one pull request per change, with tests. The author reviews and merges.
- Record each design decision in `docs/DECISIONS.md` in the same pull request.
- End each pull request that changes core rules with three questions an examiner might ask.
- Say so when the code and the thesis disagree.
