# Compatibility

The initial target is Safari on iOS 12.5.x, including iPad mini 2. Physical compatibility is unverified. The native iOS client targets iOS 15 and the Android panel contains newer syntax and CSS, so neither is a drop-in browser client for this target.

Use a small independent frontend with compatible syntax and explicit layout fallbacks. Evaluate a build transform and browser targets against the actual source; a CSS prefixer alone cannot supply container queries or flex gap. Avoid external runtime resources. Verify both orientations, certificate trust, cookies and long-running behavior on hardware.

The bootstrap client uses plain JavaScript and local resources, without optional chaining or nullish coalescing. Its syntax has been checked with modern Node only; this is not a Safari 12 parser or a physical-device test. Full-screen home-screen behavior is not implemented or verified.

WebKit reports that iOS 12 can omit SameSite cookies on subrequests for custom local domains ([WebKit bug 228261](https://bugs.webkit.org/show_bug.cgi?id=228261)). The service omits the attribute for identified iOS 12 user agents and relies on independent Origin and request-header checks for state-changing requests. This workaround still needs testing on the actual device and address.
