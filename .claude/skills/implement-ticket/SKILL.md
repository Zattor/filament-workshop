---
name: implement-ticket
description: Implement one GitHub issue of this repository test-first, review it and commit it. Use when asked to implement, build or "umsetzen" an issue or ticket by number, including when another session hands you one.
---

# Implement a ticket

The argument is an issue number of `Zattor/filament-workshop`. If none is given or it is ambiguous, ask.

This is the project's own variant of the `implement` skill from the `mattpocock-skills` plugin. That one can only be typed by the user; this one may also be invoked by a session that was handed a ticket.

## Steps

1. **Fetch the ticket** with `gh issue view <number> --comments` and state its title before starting. Read its parent (the specification, issue 18) for the sections the ticket names, plus `GLOSSARY.md` and the ADRs in `docs/adr/` that touch the area.

2. **Build it test-first.** Call the Skill tool with `mattpocock-skills:tdd`. The seams are already agreed in the specification's "Testing Decisions", so do not stop to ask for them:
   - Whole flows run as HTTP requests through `WebApplicationFactory` against a real SQLite file, using the helpers in `tests/FilamentWorkshop.Tests/Support`.
   - Only three things are replaced: the clock, the port for push delivery, and the catalogue source.
   - bUnit only for the interactive search island; operator commands through the application's own entry point.
   
   Work in vertical slices: one failing test, then the code that makes it pass. Every acceptance criterion of the ticket ends up with a test, or with a stated reason why no HTTP test can show it.

3. **Check as you go.** Run `dotnet build` regularly, single test classes regularly (`dotnet test --filter <ClassName>`), and the full suite (`dotnet test`) once at the end.

4. **Schema changes** need an EF migration:
   `dotnet tool restore`, then
   `dotnet ef migrations add <Name> --project src/FilamentWorkshop.Infrastructure --startup-project src/FilamentWorkshop.Infrastructure --output-dir Persistence/Migrations`.
   Never edit or delete an existing migration unless told to.

5. **Review.** Call the Skill tool with `mattpocock-skills:code-review`, with the commit you started from as the fixed point. Fix what is clearly worth fixing; list the rest.

6. **Commit** to the current branch with the issue number in the subject, for example `Add operator pages for invitations (#21)`. One commit per ticket. Leave changes you did not make (for example an edited `GLOSSARY.md`) out of the commit.

## Limits

- Do not push, open a pull request, close the issue or merge unless the user asked for it.
- If the task that handed you the ticket sets further constraints (files to stay out of, a branch to stay on), they take precedence over this skill.

## Report

End with: what was built, per acceptance criterion where it is not obvious; what is left open or was decided without the specification saying so; anything not verified (for example behaviour that only a browser shows); and which files shared with other areas were touched.
