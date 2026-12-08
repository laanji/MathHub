BEGIN;
SET LOCAL lock_timeout='10s';
SET LOCAL statement_timeout='45s';
-- Only legacy, explicitly named, inactive integration fixtures. Never CASCADE.
LOCK TABLE groups.courses, groups.cohort_groups, groups.enrollments,
 learning.teachers, learning.lessons, learning.homeworks, learning.submissions,
 learning.attendance, learning.modules, learning.reviews, learning.teacher_documents,
 billing.ledger, billing.demo_checkouts IN EXCLUSIVE MODE;
CREATE TEMP TABLE cleanup_courses ON COMMIT DROP AS
 SELECT id FROM groups.courses WHERE NOT active AND title ~ '^Перевірка інтеграції lab5\.[0-9]{14}$';
CREATE TEMP TABLE cleanup_groups ON COMMIT DROP AS
 SELECT id FROM groups.cohort_groups WHERE course_id IN (SELECT id FROM cleanup_courses);
CREATE TEMP TABLE cleanup_lessons ON COMMIT DROP AS
 SELECT id FROM learning.lessons WHERE group_id IN (SELECT id FROM cleanup_groups);
CREATE TEMP TABLE cleanup_homeworks ON COMMIT DROP AS
 SELECT id FROM learning.homeworks WHERE lesson_id IN (SELECT id FROM cleanup_lessons);
CREATE TEMP TABLE cleanup_teachers ON COMMIT DROP AS
 SELECT id FROM learning.teachers WHERE NOT active AND NOT verified AND user_id IS NULL
 AND display_name ~ '^Перевірка викладача lab5\.[0-9]{14}$';
DO $$ BEGIN
 IF EXISTS(SELECT 1 FROM groups.enrollments WHERE course_id IN(SELECT id FROM cleanup_courses) OR group_id IN(SELECT id FROM cleanup_groups))
 OR EXISTS(SELECT 1 FROM learning.attendance WHERE lesson_id IN(SELECT id FROM cleanup_lessons))
 OR EXISTS(SELECT 1 FROM learning.submissions WHERE homework_id IN(SELECT id FROM cleanup_homeworks))
 OR EXISTS(SELECT 1 FROM billing.ledger WHERE lesson_id IN(SELECT id FROM cleanup_lessons))
 OR EXISTS(SELECT 1 FROM learning.modules WHERE group_id IN(SELECT id FROM cleanup_groups))
 OR EXISTS(SELECT 1 FROM learning.teacher_documents WHERE teacher_id IN(SELECT id FROM cleanup_teachers))
 OR EXISTS(SELECT 1 FROM learning.reviews WHERE teacher_id IN(SELECT id FROM cleanup_teachers))
 OR EXISTS(SELECT 1 FROM groups.courses WHERE teacher_id IN(SELECT id FROM cleanup_teachers) AND id NOT IN(SELECT id FROM cleanup_courses))
 OR EXISTS(SELECT 1 FROM groups.cohort_groups WHERE teacher_id IN(SELECT id FROM cleanup_teachers) AND id NOT IN(SELECT id FROM cleanup_groups))
 OR EXISTS(SELECT 1 FROM learning.lessons WHERE teacher_id IN(SELECT id FROM cleanup_teachers) AND id NOT IN(SELECT id FROM cleanup_lessons))
 THEN RAISE EXCEPTION 'Fixtures have user records or references outside the cleanup set; nothing deleted'; END IF;
END $$;
SELECT json_build_object('courses',(SELECT count(*) FROM cleanup_courses),
 'teachers',(SELECT count(*) FROM cleanup_teachers),'groups',(SELECT count(*) FROM cleanup_groups),
 'lessons',(SELECT count(*) FROM cleanup_lessons),'homeworks',(SELECT count(*) FROM cleanup_homeworks));
\if :apply
DELETE FROM learning.homeworks WHERE id IN(SELECT id FROM cleanup_homeworks);
DELETE FROM learning.lessons WHERE id IN(SELECT id FROM cleanup_lessons);
DELETE FROM groups.cohort_groups WHERE id IN(SELECT id FROM cleanup_groups);
DELETE FROM groups.courses WHERE id IN(SELECT id FROM cleanup_courses);
DELETE FROM learning.teachers WHERE id IN(SELECT id FROM cleanup_teachers);
INSERT INTO platform.audit(id,actor_id,action,target_id,created_at)
 SELECT gen_random_uuid(),id,'maintenance.integration-fixtures.cleanup',gen_random_uuid(),now()
 FROM identity.users WHERE role='Administrator' ORDER BY id LIMIT 1;
COMMIT;
\else
ROLLBACK;
\endif
