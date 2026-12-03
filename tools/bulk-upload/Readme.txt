MRV-TR — Bulk upload material (MRV Monitoring Plans / FEU Monitoring Plans)
===========================================================================

Contents
--------
XML-Samples/                        Sample files (1 ship, 2 ships)
XSD/MonitoringPlans.xsd             XML schema of the Monitoring Plan upload file
Bulk data picklists-v1.1.xlsx       Code lists (flag, ship type, fuel type, emission source type, monitoring method, ...)
Readme.txt                          This file

How to upload
-------------
1. My Fleet › "Upload data in bulk" (underneath the main list).
2. Data type: MRV Monitoring Plans or FEU Monitoring Plans. Browse for the XML file.
3. "Validate file": technical validation only (mandatory fields and formats). The content is not assessed.
   The "Data upload validation" window shows the ships found / not found in My Fleet, warnings, errors and how many
   Monitoring Plans will be added, discarded or updated. "Open log file" lists every error, e.g.
       5003734: ship -> monitoringPlanShip.flag: Please enter a value
   When errors are found the "Submit file" button is disabled: correct the file and validate it again.
4. "Submit file": the "Data upload results" window confirms the upload.

Rules
-----
- One file holds up to 25 Monitoring Plans for 25 different ships. Larger fleets: produce more than one file.
- The ship (attribute shipImoNumber) must be in your My Fleet list.
- Uploading OVERWRITES the whole content of the existing Monitoring Plan of the ship. Only plans in status Draft or
  Under Revision can be updated; plans Submitted to Verifier or Assessed cannot. If the ship has no Monitoring Plan,
  a new Draft plan is created. Previous content remains available in the MP revision tab (document versions).
- Plans are NOT submitted to the verifier automatically: open each plan, address the messages shown on top of the
  plan (e.g. fuel types not in line, ship particulars different from the Ship page) and use "Submit to Verifier".
- Dates: dd-MM-yyyy. Decimal separator: '.'. Codes are case-insensitive. Multi-value fields repeat the element
  (e.g. several fuelTypeCode).
- Mandatory: ship/name, ship/shipType, ship/flag; measuringEquipmentEntry/name, appliedToCode (otherAppliedTo when
  OTHER); emissionSourceEntry/emissionSourceTypeCode, name, fuelTypeCode, monitoringMethodCode, uncertaintyTypeCode,
  uncertainty; fuelTankEntry/identification, fuelTypeCode, uncertaintyTypeCode, uncertainty;
  fuelTypeEntry/fuelOriginCode, fuelTypeCode, referenceCode (emissionFactor and methodology when USER).
- measuringEquipmentName must refer to a measuringEquipmentEntry/name of the same plan.

The system does not support web services: XML files are generated outside the system and uploaded through the
system interface. The help desk does not support users on the creation of these files.
