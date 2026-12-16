# RustyFiles upstream contributions — ALGIFRI

Prepared by Mohammed Al-Gifri (algifri1), for review by the upstream maintainers. All proposed code is MIT licensed, retaining upstream notices.

## 1. Arabic on top of RTL PR #2711

[arabic-rtl.patch](arabic-rtl.patch) applies to HalelAlbilia/rustyfiles commit 80a8fc5413dee9db85547657a10745bb8994f84c (the Hebrew/RTL PR head). It enables the existing Arabic locale, selects Arabic for Arabic Windows UI tags, keeps other languages selectable, and tests Arabic bidirectional text and switching back to English/Turkish. This is a follow-up to the RTL contributor's work, not an independent implementation of RTL.

## 2. Shell fallback conflict batching

[transfer-conflicts.patch](transfer-conflicts.patch) is prepared against gelenmedya/rustyfiles main 029feb6f5a5ac063e273abb9227b267a57d7ec45. It queues failed file transfers in one native IFileOperation across destinations instead of creating an operation for each destination folder. It also passes the exact planned destination filename. No blanket overwrite flag is used.

## Verification and limitations

The combined experimental Windows x64 V0.4 build passed rf-app library tests and the two targeted rf-win tests (the shell integration test may skip if Explorer is absent), and packaged successfully: https://github.com/algifri1/temp-product-images-20261005-db6209ab/actions/runs/49756055359 . The user exercised Arabic navigation, copy/move and conflict dialogs on a Windows desktop; 1770 conflicts were shown together by the app, a native conflict dialog also showed a much larger batch, and a move reported completed. These observations do not prove byte-for-byte integrity or that every native dialog is eliminated. The standalone transfer patch has been checked against the current main source but still needs CI on that exact base. Windows ARM64 and default-manager handover are not validated. No personal screenshots are published. Setup packaging is not part of either proposed upstream patch.

## Apply

Checkout the corresponding base in a proper upstream fork, then run `git apply --check <patch>` and `git apply <patch>`. Review and test independently. Do not combine the two changes into one pull request.
