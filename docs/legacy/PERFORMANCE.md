# P1 performance baseline

The initial engineering budgets are 20 KB HTML, 20 KB CSS, 30 KB JavaScript, three local frontend files, 500 DOM elements and a four-second default polling interval. Bounded histories retain at most 24 samples. These are working targets, not physical-device acceptance criteria.

The P1 source assets measured 9,735 bytes HTML, 8,209 bytes CSS and 15,238 bytes JavaScript. A short desktop Chromium test measured 376 DOM elements at both ends, five polls in 15 seconds and one maximum concurrent request. Its heap readings were 3,119,118 and 3,210,301 bytes; garbage collection and the short duration preclude a leak conclusion. See TESTING.md for the relay and test limitations.

Load time, render time, CPU and memory on the iPad mini 2, multi-hour operation and background suspension have not been measured. Actual Safari 12 behavior and resource use require physical validation.
