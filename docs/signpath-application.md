Dear SignPath Foundation team,

I maintain idmLite, a free, MIT-licensed HTTP and HTTPS download manager for Windows 10 and 11. The public source and build instructions are available at https://github.com/GodButDemi/idm-lite. I would like to ask whether the project can qualify for a free SignPath.io subscription and a SignPath Foundation certificate.

Version 0.11.0 is a draft. We have no public binary release or verified installation figures yet. I expect a small initial audience, including Turkish-speaking Windows users. I understand that your published conditions call for a prior release in the format to be signed. Could you advise what evidence you would accept from a project at this stage?

Windows Smart App Control has blocked locally built components, including files signed with a temporary test certificate. Free signing would help users verify the origin of our packages while keeping Windows protections enabled and the application free of charge.

The public build includes a .NET 8 desktop application and an optional native messaging host for browser integration. The bundled extensions do not read browser cookies. Feedback is sent through FormSubmit only when a user chooses to send it.

We plan to use GitHub-hosted Windows builds, source verification and manual approval for each signing request. We would like to sign our application binaries, the self-contained native host and the Inno Setup uninstaller, then sign the installer. The portable ZIP would contain the same signed binaries. Please advise how to handle the bundled runtime and generated uninstaller under your policy.

Thank you for your guidance.

GodButDemi
Maintainer, idmLite
