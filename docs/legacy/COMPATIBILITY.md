# Compatibility

The initial target is Safari on iOS 12.5.x, including iPad mini 2. Physical compatibility is unverified. The native iOS client targets iOS 15 and the Android panel contains newer syntax and CSS, so neither is a drop-in browser client for this target.

Use a small independent frontend with compatible syntax and explicit layout fallbacks. Evaluate a build transform and browser targets against the actual source; a CSS prefixer alone cannot supply container queries or flex gap. Avoid external runtime resources. Verify both orientations, certificate trust, cookies and long-running behavior on hardware.

The client uses plain JavaScript and local resources, without optional chaining or nullish coalescing. A conservative ES5 syntax gate targets Safari 12, but it does not verify browser APIs or CSS. The owner reported that pairing, CPU/RAM display and rotation were observed in the first iPad mini 2 test of the earlier MVP; no detailed timing, error, reconnection or long-running results were provided. The new dashboard and expanded metrics have not been physically tested. Full-screen home-screen behavior is not implemented or verified.

WebKit reports that iOS 12 can omit SameSite cookies on subrequests for custom local domains ([WebKit bug 228261](https://bugs.webkit.org/show_bug.cgi?id=228261)). The service omits the attribute for identified iOS 12 user agents and relies on independent Origin and request-header checks for state-changing requests. This workaround still needs testing on the actual device and address.

| Environment | Evidence | Status |
| --- | --- | --- |
| iPad mini 2, iOS 12.5.x / Safari 12 | Owner observed pairing, CPU/RAM and rotation on the earlier MVP | P1 changes and broader acceptance pending |
| Desktop Chromium | Automated P1 flow and captures, with the TLS relay described in TESTING.md | Tested in that environment; not evidence for Safari |
| Modern WebKit | No P1 run | Pending |
| Older Android browsers | No P1 run | Pending; no compatibility claim |
| Other browsers | No P1 run | Pending; no compatibility claim |
