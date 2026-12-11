# VPN STAR - Windows app

Windows version of the VPN STAR Android app (same look and features).

## How it works
- WPF app (.NET Framework 4.5, AnyCPU: runs as 32-bit on 32-bit Windows and 64-bit on 64-bit Windows).
- Uses the VPN client built into Windows (L2TP/IPsec with pre-shared key). Windows 8.1 and newer: PowerShell
  `Add-VpnConnection`; Windows 7/8: phonebook entry + `RasSetCredentials`.
- Connection logic is the same as on Android: smart server + backup domain, country list, auto reconnect,
  "authentication failed" retry for 2 minutes, saved login (encrypted with Windows DPAPI), kill switch
  (Windows Firewall rules named `VPNSTAR-KS`), Persian/English UI, log screen.
- The app asks for administrator rights (needed for VPN profile, MTU/DNS and firewall changes).
- Protocols: Smart (default: L2TP first, then SSTP after repeated failures), L2TP/IPsec, SSTP (Windows built-in client; the server certificate must be trusted by Windows and match the name). PPTP uses the Windows built-in PPTP client (TCP 1723 + GRE).

## Build the installer (no Windows PC needed)
1. Put everything of this folder (including `.github`) in a GitHub repository.
2. Actions > "Build Windows installer" > Run workflow.
3. Download the artifact `VPNSTAR-Smart-Windows-App` -> `VPNSTAR Smart Windows App.exe`.

## Requirements on the user's PC
- Windows 7 SP1 or newer (32/64 bit). Windows 10/11 already include .NET Framework 4.8.
  Windows 7 / 8 need .NET Framework 4.5 or newer (the installer tells the user if it is missing).
- Unsigned installer: Windows SmartScreen may show "unknown publisher" -> More info > Run anyway.
