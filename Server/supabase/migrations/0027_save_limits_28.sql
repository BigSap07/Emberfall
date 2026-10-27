-- 0027: save_limits follows the save format to version 28 (R81: answer walls that wear down, Docs/FEEL-STUDY-R80.md).
--
-- WRITTEN, NOT APPLIED. A numbered migration so CheckServerAcceptsWhatThisBuildWrites (Tools/DevHarness/BugHuntChecks.cs)
-- can read it in order and stay green once SaveSerializer.CurrentVersion is 28.
--
-- WHEN. Before a build that can write a version 28 save reaches a cloud player. SaveSerializer stamps 28 only on a
-- save that holds the `answerWall` block, and nothing writes that block while AnswerWallSwitch is off, so until the
-- walls are switched on every save is still 27 or lower. push_save refuses a version above max_save_version, and a
-- player whose saves are refused stops syncing.
--
-- Needs 0013 (it creates the row) and 0026 (the same step for 27).
--
-- ONLY EVER RAISES THE ROW. greatest() keeps a value an operator already raised by hand, so this is safe to run on a
-- project where the update was pasted in already, and safe to run twice. It reads and changes nothing else, grants
-- nothing and creates nothing.

update public.save_limits
   set max_save_version = greatest(max_save_version, 28),
       updated_at = now()
 where id;

-- Read-only: what the row says now. Expect max_save_version 28 (or higher, if raised by hand).
-- select max_save_version, max_document_bytes, updated_at from public.save_limits;
