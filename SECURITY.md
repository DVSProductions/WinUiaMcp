# Security

WinUiaMcp can operate any app of the user's desktop session that the MCP client points it at, within its
rules: every call is scoped to one target, it sends no real input (no mouse or keyboard injection), it
changes no focus or foreground, and it starts or kills no programs. The one exception: uninstalling leaves
a one-time command that Windows runs at the next sign-in to delete the install folder. Register it only with MCP clients you trust: a client that can call its tools
can read and change what those tools can reach in your session.

It runs locally and sends nothing anywhere.

Report a security issue in the repository's issue tracker, or privately to the maintainer through GitHub
(the repository's Security tab).
