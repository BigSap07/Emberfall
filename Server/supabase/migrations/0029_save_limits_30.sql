-- 0029: save_limits follows the save format to version 30 (PG4: the Labyrinth's band record, DESIGN-PROGRESSION.md).
--
-- WRITTEN, NOT APPLIED. A numbered migration so CheckServerAcceptsWhatThisBuildWrites (Tools/DevHarness/BugHuntChecks.cs)
-- can read it in order and stay green once SaveSerializer.CurrentVersion is 30.
--
-- WHEN. Before a build that can write a version 30 save reaches a cloud player. SaveSerializer stamps 30 only on a
-- save that holds a Labyrinth band record, which is written when a floor from depth 11 is attempted while
-- LabyrinthSwitch is on, so a save without one is still 29 or lower. push_save refuses a version above
-- max_save_version, and a player whose saves are refused stops syncing.
--
-- Needs 0013 (it creates the row) and 0028 (the same step for 29).
--
-- ONLY EVER RAISES THE ROW. greatest() keeps a value an operator already raised by hand, so this is safe to run on a
-- project where the update was pasted in already, and safe to run twice. It reads and changes nothing else, grants
-- nothing and creates nothing.

update public.save_limits
   set max_save_version = greatest(max_save_version, 30),
       updated_at = now()
 where id;

-- Read-only: what the row says now. Expect max_save_version 30 (or higher, if raised by hand).
-- select max_save_version, max_document_bytes, updated_at from public.save_limits;
