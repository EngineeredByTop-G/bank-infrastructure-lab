PRAGMA journal_mode=DELETE;
CREATE TABLE IF NOT EXISTS instructions(stream TEXT,epoch TEXT,id TEXT,digest TEXT,received TEXT,state TEXT,reason TEXT,event TEXT,request TEXT,PRIMARY KEY(stream,epoch,id)) STRICT;
CREATE TABLE IF NOT EXISTS events(stream TEXT,epoch TEXT,seq INTEGER,event TEXT,instruction TEXT,asset TEXT,src TEXT,dst TEXT,units INTEGER CHECK(units>0),digest TEXT,committed TEXT,
 PRIMARY KEY(stream,epoch,seq),UNIQUE(stream,epoch,event),UNIQUE(stream,epoch,instruction),
 FOREIGN KEY(stream,epoch,instruction) REFERENCES instructions(stream,epoch,id)) STRICT;
CREATE TABLE IF NOT EXISTS positions(book TEXT,stream TEXT,epoch TEXT,asset TEXT,account TEXT,units INTEGER NOT NULL CHECK(units>=0),PRIMARY KEY(book,stream,epoch,asset,account)) STRICT;
CREATE TABLE IF NOT EXISTS cursors(book TEXT,stream TEXT,epoch TEXT,seq INTEGER CHECK(seq>=0),PRIMARY KEY(book,stream,epoch)) STRICT;
CREATE TABLE IF NOT EXISTS mirror_receipts(stream TEXT,epoch TEXT,seq INTEGER,digest TEXT,PRIMARY KEY(stream,epoch,seq),FOREIGN KEY(stream,epoch,seq) REFERENCES events(stream,epoch,seq)) STRICT;
CREATE TABLE IF NOT EXISTS snapshots(id TEXT,book TEXT,stream TEXT,epoch TEXT,cut INTEGER,asset TEXT,account TEXT,units INTEGER CHECK(units>=0),PRIMARY KEY(id,asset,account)) STRICT;
CREATE TABLE IF NOT EXISTS inventory(stream TEXT,epoch TEXT,asset TEXT,account TEXT,PRIMARY KEY(stream,epoch,asset,account)) STRICT;
CREATE TABLE IF NOT EXISTS decisions(id TEXT PRIMARY KEY,request INTEGER,account TEXT,asset TEXT,official TEXT,mirror TEXT,cut INTEGER,flags TEXT,shortfall INTEGER,outcome TEXT,policy TEXT,at TEXT) STRICT;
CREATE TABLE IF NOT EXISTS exceptions(run TEXT,evaluation TEXT REFERENCES decisions(id),books TEXT,cut INTEGER,account TEXT,asset TEXT,official INTEGER,mirror INTEGER,delta INTEGER,reason TEXT,resolution TEXT) STRICT;
CREATE TABLE IF NOT EXISTS quarantine(id TEXT PRIMARY KEY,stream TEXT,epoch TEXT,seq INTEGER,original TEXT,competing TEXT,observed TEXT) STRICT;
CREATE TABLE IF NOT EXISTS decision_records(
 evaluation TEXT PRIMARY KEY REFERENCES decisions(id), run TEXT NOT NULL,
 stream TEXT NOT NULL, epoch TEXT NOT NULL, applied INTEGER NOT NULL,
 head INTEGER, source TEXT NOT NULL, details TEXT NOT NULL
) STRICT;
CREATE TABLE IF NOT EXISTS resolutions(
 evaluation TEXT PRIMARY KEY REFERENCES decisions(id),
 resolved_by TEXT NOT NULL REFERENCES decisions(id),
 CHECK(evaluation<>resolved_by)
) STRICT;
CREATE INDEX IF NOT EXISTS decision_by_book ON decision_records(stream,epoch);
CREATE INDEX IF NOT EXISTS exception_by_decision ON exceptions(evaluation);
CREATE TRIGGER IF NOT EXISTS instructions_DELETE BEFORE DELETE ON instructions BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS instructions_UPDATE BEFORE UPDATE ON instructions
WHEN OLD.state IS NOT 'PENDING' OR NEW.state NOT IN ('COMMITTED','REJECTED') OR NEW.state IS NULL
 OR NEW.request IS NOT OLD.request OR NEW.digest IS NOT OLD.digest
 OR NEW.stream IS NOT OLD.stream OR NEW.epoch IS NOT OLD.epoch
 OR NEW.id IS NOT OLD.id OR NEW.received IS NOT OLD.received
BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS decision_records_UPDATE BEFORE UPDATE ON decision_records BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS decision_records_DELETE BEFORE DELETE ON decision_records BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS resolutions_UPDATE BEFORE UPDATE ON resolutions BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS resolutions_DELETE BEFORE DELETE ON resolutions BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS exceptions_UPDATE BEFORE UPDATE ON exceptions BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS exceptions_DELETE BEFORE DELETE ON exceptions BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS events_UPDATE BEFORE UPDATE ON events BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS events_DELETE BEFORE DELETE ON events BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS snapshots_UPDATE BEFORE UPDATE ON snapshots BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS snapshots_DELETE BEFORE DELETE ON snapshots BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS decisions_UPDATE BEFORE UPDATE ON decisions BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS decisions_DELETE BEFORE DELETE ON decisions BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS mirror_receipts_UPDATE BEFORE UPDATE ON mirror_receipts BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS mirror_receipts_DELETE BEFORE DELETE ON mirror_receipts BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS quarantine_UPDATE BEFORE UPDATE ON quarantine BEGIN SELECT RAISE(ABORT,'immutable'); END;
CREATE TRIGGER IF NOT EXISTS quarantine_DELETE BEFORE DELETE ON quarantine BEGIN SELECT RAISE(ABORT,'immutable'); END;
