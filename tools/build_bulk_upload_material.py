"""MRV-TR — Bulk_Upload_Material.zip üretir (Support › FAQ › "here" bağlantısı).

THETIS'teki paketle aynı düzen:
  <tarih>/XML-Samples/*.xml   örnek dosyalar
  <tarih>/XSD/MonitoringPlans.xsd
  <tarih>/Bulk data picklists-v1.1.xlsx   kod listeleri
  <tarih>/Readme.txt

Kodlar src/MrvTr.Api/MonitoringPlanXml/MpXmlParser.cs ile aynı olmalı (MonitoringPlanXmlTests örnek dosyaları ayrıştırır).
Çalıştırma:  python tools/build_bulk_upload_material.py
"""
import io
import os
import zipfile

from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'frontend', 'public', 'downloads', 'Bulk_Upload_Material.zip')
SAMPLES = os.path.join(ROOT, 'tools', 'bulk-upload')
FOLDER = '20261129'

PICKLISTS = {
    'Flag - Country': [('TR', 'Türkiye'), ('MT', 'Malta'), ('PT', 'Portugal'), ('GR', 'Greece'), ('CY', 'Cyprus'), ('DE', 'Germany'),
                       ('NL', 'Netherlands'), ('IT', 'Italy'), ('ES', 'Spain'), ('FR', 'France'), ('BE', 'Belgium'), ('DK', 'Denmark'),
                       ('NO', 'Norway'), ('GB', 'United Kingdom'), ('LR', 'Liberia'), ('MH', 'Marshall Islands'), ('PA', 'Panama'),
                       ('SG', 'Singapore'), ('HK', 'Hong Kong'), ('BS', 'Bahamas'), ('AW', 'Aruba (NL)'), ('KY', 'Cayman Islands, UK')],
    'Ship type': [('BULK', 'Bulk carrier'), ('CHEMICAL', 'Chemical tanker'), ('COMBINATION', 'Combination carrier'),
                  ('CONTAINER', 'Container ship'), ('CONTAINER_RORO', 'Container/ro-ro cargo ship'), ('GAS', 'Gas carrier'),
                  ('GENERAL_CARGO', 'General cargo ship'), ('LNG', 'LNG carrier'), ('OIL', 'Oil tanker'), ('OTHER', 'Other ship types'),
                  ('PASSENGER', 'Passenger ship'), ('REFRIGERATED', 'Refrigerated cargo carrier'), ('ROPAX', 'Ro-pax ship'),
                  ('RORO', 'Ro-ro ship'), ('VEHICLE', 'Vehicle carrier')],
    'Fuel type': [('HFO', 'Heavy fuel oil (HFO)'), ('LFO', 'Light fuel oil (LFO)'), ('MDO', 'Diesel oil (MDO)'), ('MGO', 'Gas oil (MGO)'),
                  ('LNG', 'Liquefied natural gas (LNG)'), ('LPG_BUTANE', 'Liquefied petroleum gas (Butane) (LPG_BUTANE)'),
                  ('LPG_PROPANE', 'Liquefied petroleum gas (Propane) (LPG_PROPANE)'), ('METHANOL', 'Methanol (METHANOL)'),
                  ('ETHANOL', 'Ethanol (ETHANOL)'), ('OTHER', 'Other (OTHER)')],
    'Emission source type': [('MAIN_ENGINE', 'Main engine'), ('AUXILIARY_ENGINE', 'Auxiliary engine'), ('BOILER', 'Boiler'),
                             ('GAS_TURBINE', 'Gas turbine'), ('INERT_GAS_GENERATOR', 'Inert gas generator'), ('OTHER', 'Other')],
    'Monitoring method': [('METHOD_A', 'Method A: BDN and period stock takes of fuel tanks'),
                          ('METHOD_B', 'Method B: Bunker fuel tank monitoring on-board'),
                          ('METHOD_C', 'Method C: Flow meters for applicable combustion processes'),
                          ('METHOD_D', 'Method D: Direct CO2 emissions measurement')],
    'Uncertainty type': [('DEFAULT', 'Default values'), ('SHIP_SPECIFIC', 'Ship specific estimate')],
    'Applied to': [('EMISSION_SOURCES', 'Emission Sources'), ('EXHAUST_GAS_DUCT', 'Exhaust gas duct'), ('FUEL_LINE', 'Fuel line'),
                   ('OTHER', 'Other (otherAppliedTo mandatory)'), ('TANKS', 'Tanks')],
    'Density method': [('FUEL_SUPPLIER', 'Fuel supplier'), ('LABORATORY_TEST', 'Laboratory test'),
                       ('MEASUREMENT_SYSTEMS', 'Measurement systems / On-board measurement systems')],
    'Fuel origin': [('FOSSIL', 'Fossil fuel'), ('FOSSIL_OIL', 'Fossil oil fuel'), ('NON_FOSSIL', 'Non-fossil fuel')],
    'EF reference': [('DEFAULT', 'Default (MEPC.245(66)) — emissionFactor taken from the default table'),
                     ('USER', 'Defined by user — emissionFactor and methodology mandatory')],
    'Procedure': [('MEAS_RECORDING', 'Measuring equipment: recording, retrieving, transmitting and storing information (standard rows)'),
                  ('MEAS_QA', 'Measuring equipment: quality assurance of measuring equipment (standard rows)'),
                  ('SRC_UPDATE', 'Emission sources: update of CO2 emission sources (standard rows)'),
                  ('FC_BUNKER', 'Fuel consumption: fuel bunkered and fuel in tanks (standard rows)'),
                  ('FC_CROSSCHECK', 'Fuel consumption: cross-checks BDN / on-board measurement (standard rows)'),
                  ('FC_DIFFERENTIATED', 'Fuel consumption: differentiated reporting criteria (standard rows)'),
                  ('FC_DATA_GAPS', 'Fuel consumption: data gaps (standard rows)'),
                  ('NAV_EXEMPTION', 'Navigation: exemptions (minimumVoyages, allVoyagesStartOrEndInMemberState, exemptionConditionsFulfilled)'),
                  ('NAV_VOYAGES', 'Navigation: list of voyages (navigation rows)'),
                  ('NAV_DISTANCE', 'Navigation: distance per voyage (navigation rows)'),
                  ('NAV_TIME', 'Navigation: time spent at sea (navigation rows)'),
                  ('NAV_GAP_DISTANCE', 'Navigation: data gaps regarding distance travelled (data gap rows)'),
                  ('NAV_GAP_TIME', 'Navigation: data gaps regarding time spent at sea (data gap rows)'),
                  ('CARGO', 'Cargo: amount of cargo carried & number of passengers (cargo rows)'),
                  ('CARGO_GAP', 'Cargo: data gaps regarding cargo carried (data gap rows)'),
                  ('QA_IT', 'Control activities: quality assurance and reliability of IT (standard rows)'),
                  ('INTERNAL_REVIEW', 'Control activities: internal reviews and validation of data (standard rows)'),
                  ('CORRECTIONS', 'Control activities: corrections and corrective actions (standard rows)'),
                  ('OUTSOURCED', 'Control activities: outsourced activities (standard rows)'),
                  ('DOCUMENTATION', 'Control activities: documentation (standard rows)'),
                  ('FURTHER_INFO', 'Further information (standard rows)')],
}
ROWS = {
    'standard rows': 'title, reference, version, description, responsible, location, itSystem',
    'navigation rows': 'title, reference, version, description, responsible, formulaeAndDataSources, location, itSystem',
    'cargo rows': 'title, reference, version, description, unitOfCargo, responsible, formulaeAndDataSources, location, itSystem',
    'data gap rows': 'title, formulae, description, responsible, dataSources, location, itSystem',
}


def picklists_xlsx() -> bytes:
    wb = Workbook()
    wb.remove(wb.active)
    head = Font(bold=True, color='FFFFFF')
    fill = PatternFill('solid', fgColor='1F6F8B')
    for name, rows in PICKLISTS.items():
        ws = wb.create_sheet(name[:31])
        ws.append(['Code', 'Description'])
        for cell in ws[1]:
            cell.font, cell.fill = head, fill
        for r in rows:
            ws.append(list(r))
        ws.column_dimensions['A'].width = 24
        ws.column_dimensions['B'].width = 95
    ws = wb.create_sheet('Procedure rows')
    ws.append(['Row set', 'Child elements of procedureEntry (in this order)'])
    for cell in ws[1]:
        cell.font, cell.fill = head, fill
    for k, v in ROWS.items():
        ws.append([k, v])
    ws.column_dimensions['A'].width = 20
    ws.column_dimensions['B'].width = 110
    buf = io.BytesIO()
    wb.save(buf)
    return buf.getvalue()


def main():
    files = {
        f'{FOLDER}/XSD/MonitoringPlans.xsd': os.path.join(SAMPLES, 'MonitoringPlans.xsd'),
        f'{FOLDER}/XML-Samples/MP_sample_1_ship.xml': os.path.join(SAMPLES, 'MP_sample_1_ship.xml'),
        f'{FOLDER}/XML-Samples/MP_sample_2_ships.xml': os.path.join(SAMPLES, 'MP_sample_2_ships.xml'),
        f'{FOLDER}/Readme.txt': os.path.join(SAMPLES, 'Readme.txt'),
    }
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with zipfile.ZipFile(OUT, 'w', zipfile.ZIP_DEFLATED) as z:
        for arc, src in files.items():
            z.write(src, arc)
        z.writestr(f'{FOLDER}/Bulk data picklists-v1.1.xlsx', picklists_xlsx())
    print('written', OUT)


if __name__ == '__main__':
    main()
