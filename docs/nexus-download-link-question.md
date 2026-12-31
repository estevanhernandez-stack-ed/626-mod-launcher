# Nexus question: `nxm:` links and `download_link` for free accounts

> Reply in the existing Nexus Mods Support thread (the app-registration thread, support@nexusmods.com).
> Gate for slices 3 and 4 of `docs/superpowers/specs/2026-12-29-outside-activation-design.md`, Section 3.
> Record Nexus's answer under "Reply" below.

---

**Subject:** 626 Mod Launcher: handling "Mod Manager Download" (nxm) links

Hi Nexus Mods team,

Thanks again for your help with the OAuth registration for 626 Mod Launcher. I have a question before we build our next feature. It changes a statement I made in this thread, so I want to ask first.

Earlier I wrote that the app never downloads mod files through the API. That is still true today. We now want to support the "Mod Manager Download" button, so that 626 can be the program that opens `nxm://` links. Before we write any code, I want your confirmation that this is allowed, and what you require of it.

**What we plan**

- The person turns it on in Settings. It is off by default. 626 never takes `nxm:` links from Vortex or another manager on its own.
- The person clicks "Mod Manager Download" on a mod page. 626 receives the `nxm://` link and calls `GET /v1/games/{domain}/mods/{mod_id}/files/{file_id}/download_link.json` with the `key` and `expires` from the link. The call uses the person's own OAuth sign-in and our `Application-Name` and `Application-Version` headers.
- 626 downloads that one file to the person's machine and checks the MD5 if you return one. Before anything is installed, the person reviews it and confirms.
- One link gives one download. There is no retry, no background download, no queue, and no bulk download. An expired link tells the person to click the button on Nexus again.
- 626 keeps the downloaded archive on the person's own machine only. We never re-host or redistribute a file.
- 626 records the mod id and file id so that its existing update check can flag a newer version.
- We do not work around Premium. A free account gets a download only through the link your site gives after its normal download flow.

**Our questions**

1. May our registered application call `download_link.json` for free (non-Premium) accounts, with the `key` and `expires` from an `nxm://` link, through the person's OAuth token?
2. Does this need an extra OAuth scope on our application? If so, which scope, and can you add it?
3. What does the API Acceptable Use Policy require of a public manager that downloads files this way? For example: rate limits, required headers, or rules about where the file may be stored.
4. Is there anything we must do or show when 626 registers itself as the `nxm:` handler?

If the answer is no, we will not build it, and the "Mod Manager Download" button stays with the other managers. Thanks for your time.

Estevan Hernandez
626Labs LLC

---

## Reply

Sent 2026-12-30, 1:47 PM CT, as a reply in the "626 Labs Mod Manager API Use" thread (ticket HS:3380455079).
Sent as plain text, without the markdown above.

_(no reply yet)_
