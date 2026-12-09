-- ============== A COMPANY'S OWN DOCTORS' SHEET (owner 2026-12-03, point B) ==============
-- The owner's words for point B: the companies tab carries a doctors section beside its reps
-- section, and the Doctors page itself stays exactly as it is.
--
-- A doctor is a customer whose category is 'doctor' (migration 023) - the shop keeps ONE phone
-- book and ONE rate tier, and a bill still points at a real customer id. This table only adds the
-- **company link**: which companies' medicines this doctor writes. A doctor may be on several
-- companies' sheets; the same doctor twice on ONE sheet is one line (the service matches him by
-- id, and a double click cannot make a twin).
--
-- `visit_day`: 1 = Monday ... 7 = Sunday, NULL = no fixed day - the same column meaning the reps
-- use (023, 043), so the sheet and the week view cannot disagree about what a number means.
--
-- `active`: a doctor taken off a sheet is deactivated, never deleted (D-00b): the black box keeps
-- the line, and putting him back is simply reactivating it. The customer row itself is NEVER
-- touched by this table - his phone, his bills and his prescriptions stay exactly where they are.
CREATE TABLE IF NOT EXISTS company_doctors (
    id         INTEGER PRIMARY KEY AUTOINCREMENT,
    company_id INTEGER NOT NULL REFERENCES companies(id),
    doctor_id  INTEGER NOT NULL REFERENCES customers(id),
    visit_day  INTEGER,
    note       TEXT,
    active     INTEGER NOT NULL DEFAULT 1,
    created_at TEXT    NOT NULL DEFAULT (datetime('now','localtime'))
);

CREATE INDEX IF NOT EXISTS idx_company_doctors_company
    ON company_doctors(company_id, active, visit_day);

CREATE INDEX IF NOT EXISTS idx_company_doctors_doctor
    ON company_doctors(doctor_id, active);

-- No UNIQUE index on (company_id, doctor_id) on purpose: the owner's own rows may already hold a
-- doctor twice on one sheet after an import, and a constraint would refuse to open such a file.
-- The rule lives where the owner asked for it (SaveCompanyDoctor: same doctor = same line).
