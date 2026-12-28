# Enabling SignPath code signing

This is the checklist and the release-workflow snippet to turn on free
Authenticode signing via the SignPath Foundation open-source program.
Nothing here is active yet — the release workflow still ships **unsigned**
until these steps are done.

## Before you apply

1. Enable two-factor authentication (MFA) on your GitHub account. SignPath
   requires it on both GitHub and SignPath.
2. Make this repository public.
3. Publish at least one GitHub Release (an unsigned `v2.0.4` is fine). SignPath
   requires a prior release in the form that will be signed.
4. Confirm the README links the "Code signing policy" (it does) and that
   `LICENSE` is an OSI-approved license (MIT).

## Apply

- Apply at https://signpath.org/apply and link this repository and the release.
- SignPath reviews the project. Approval is not instant and not guaranteed.

## After approval — add signing to the release

SignPath gives you an Organization ID, a project slug and a signing-policy slug,
plus an API token (store it as the `SIGNPATH_API_TOKEN` repository **secret**).
Set a repository **variable** `ENABLE_SIGNPATH` to `true` to turn the step on.

In `.github/workflows/build.yml`, in the `release` job, after the artifact is
downloaded and before "Create GitHub Release", insert:

```yaml
      - name: Sign installer via SignPath
        if: vars.ENABLE_SIGNPATH == 'true'
        uses: signpath/github-action-submit-signing-request@v1
        with:
          api-token: ${{ secrets.SIGNPATH_API_TOKEN }}
          organization-id: ${{ vars.SIGNPATH_ORGANIZATION_ID }}
          project-slug: betterradio
          signing-policy-slug: release-signing
          github-artifact-id: ${{ needs.build.outputs.artifact-id }}
          wait-for-completion: true
          output-artifact-directory: dist-signed
```

Then point the "Create GitHub Release" step at the signed file in
`dist-signed/` when `ENABLE_SIGNPATH == 'true'`, and recompute its SHA-256.

Signing the inner `BetterRadio.exe` as well (not just the installer) means
signing it before NSIS packaging — a second submission round-trip. Start with
the installer; add the inner exe later if wanted.
