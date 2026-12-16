-- 0028: save_limits follows the save format to version 29 (PG3: Recollection, growth past the Level cap, DESIGN-PROGRESSION.md).
--
-- WRITTEN, NOT APPLIED. A numbered migration so CheckServerAcceptsWhatThisBuildWrites (Tools/DevHarness/BugHuntChecks.cs)
-- can read it in order and stay green once SaveSerializer.CurrentVersion is 29.
--
-- WHEN. Before a build that can write a version 29 save reaches a cloud player. SaveSerializer stamps 29 only on a
-- save where at least one hero holds a Recollection tier above 0, and nothing buys a tier while RecollectionSwitch
-- is off, so a save without a tier is still 28 or lower. push_save refuses a version above max_save_version, and a
-- player whose saves are refused stops syncing.
--
-- Needs 0013 (it creates the row) and 0027 (the same step for 28).
--
-- ONLY EVER RAISES THE ROW. greatest() keeps a value an operator already raised by hand, so this is safe to run on a
-- project where the update was pasted in already, and safe to run twice. It reads and changes nothing else, grants
-- nothing and creates nothing.

update public.save_limits
   set max_save_version = greatest(max_save_version, 29),
       updated_at = now()
 where id;

-- Read-only: what the row says now. Expect max_save_version 29 (or higher, if raised by hand).
-- select max_save_version, max_document_bytes, updated_at from public.save_limits;
