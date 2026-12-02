# CamelGraph v0.52.0: oriented boxes for zone and equipment checks (personal-use edition with installer)

> **Personal use only.** This download (GitHub, bimcamel.com) is the free *Personal use* edition under the PolyForm Noncommercial License 1.0.0: learning, hobby projects, research, and charities, schools, universities, public research bodies and government institutions. **For professional use** (work at a company, a consultancy or design office, a paid project or product) a copy for the **Autodesk App Store** is **coming soon**; it will come with a commercial licence from BIMCamel. It is the same program in both editions.


## What is new since 0.51.2

* **`ModelItem.OrientedBoundingBox`** fits a tight, rotated box around the real geometry of an item and everything below it. Navisworks only has boxes that stay on the world axes, which are far too big for a turned zone volume or a pipe at an angle. `upright` (default) keeps the box standing and finds the exact smallest plan rectangle; `full` may also tilt.
* **Ten `OrientedBox.*` nodes:** `FromPoints`, `FromBoundingBox`, `Center`, `Size`, `Volume`, `Corners`, `ToBoundingBox`, `Contains` (is a point inside the box), `ContainsBox` and `Intersects`. A common use: take the centre of an element and ask `OrientedBox.Contains` whether it is inside a zone volume.

The geometry is read through the Navisworks COM interface and has not been tried inside Navisworks. Nothing in this release was tried inside Navisworks; `docs/QA_CHECKLIST.md` lists what to try.


Questions and problems: support@bimcamel.com, or the issue form on GitHub. The full list is in `CHANGELOG.md`.

Only Navisworks Manage 2024 has been seen running CamelGraph in the field; 2025, 2026 and Simulate are built and installed the same way but not yet confirmed. **Help > Run Self-Test** checks the nodes against your own model.
