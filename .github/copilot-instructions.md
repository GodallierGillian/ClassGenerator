# AI instructions

- Read the existing project documentation and relevant code before making changes.
- Preserve the project's architecture, business rules, established conventions, and existing work.
- Coordinate Copilot and Claude only through a real available channel; otherwise say so and continue without inventing a discussion or sharing secrets.
- Use the existing .NET build and tests appropriate to the change; report checks that could not run. Document public APIs according to existing conventions.
- Every source folder has a `README.md` describing its role and files: update it when files are added, moved or removed.
- Do not impose new dependencies, CI, security tools, or documentation requirements without user agreement.
- Work on a branch and integrate into `develop` through a pull request; do not push changes directly to `develop`.
- Before completion, review the need, complexity, resource use, security and licensing implications. Do not claim an audit that was not performed.
