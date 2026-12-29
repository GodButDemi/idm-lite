"use strict";
// This private extension page is opened only in response to a user setup action.
// The browser may require a second click before handing off to Windows.
if (location.search === "?open=1") document.getElementById("setup").click();
