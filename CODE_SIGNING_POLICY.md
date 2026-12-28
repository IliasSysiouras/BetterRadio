# Code signing policy

Windows release artifacts of **BetterRadio**, published from the public
[`IliasSysiouras/BetterRadio`](https://github.com/IliasSysiouras/BetterRadio)
repository, are Authenticode-signed through the free SignPath Foundation
open-source program, once the project's application is approved.

> Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

This policy applies only to the open-source release artifacts built from this
repository (for example `BetterRadio-Setup.exe`). The code signing certificate
is issued to, and identifies, **SignPath Foundation** as the publisher.

## Team roles

| Role | Member | Responsibilities |
| --- | --- | --- |
| Author | anyone | May open a pull request. |
| Reviewer | [@IliasSysiouras](https://github.com/IliasSysiouras) | Reviews changes from non-committers before they are merged. |
| Approver | [@IliasSysiouras](https://github.com/IliasSysiouras) | Approves every production signing request. |

## Source and build

Signed artifacts are produced only by GitHub Actions
(`.github/workflows/build.yml`) from tagged commits in the public
`IliasSysiouras/BetterRadio` repository. Build scripts and CI configuration are
part of the source covered by this policy. Bundled Windows system components are
not signed with the project certificate.

## Privacy

This program will not transfer any information about users to any other party,
except as needed to deliver the download, or as requested by the user.
