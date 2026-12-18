--Student E: new queries added after TA feedback
--(Copy them into the team's queries.sql and change the numbers to match)

--Query 1
--Screen 27 (Review Report): show the possible duplicates of a LOST report.
--Same category, a similar item name, and not the report itself.
SELECT l.lost_id AS report_id, l.item_name, l.date_lost AS report_date,
       l.report_status, u.name AS reported_by
FROM   lost_report l
JOIN   users u ON u.user_id = l.user_id
WHERE  l.category_id = @catId
  AND  l.lost_id <> @id
  AND  (l.item_name LIKE '%' + @keyword + '%' OR @keyword LIKE '%' + l.item_name + '%')
ORDER BY l.date_lost DESC;

--Query 2
--Screen 27 (Review Report): show the possible duplicates of a FOUND report.
SELECT f.found_id AS report_id, f.item_name, f.date_found AS report_date,
       f.report_status, u.name AS reported_by
FROM   found_report f
JOIN   users u ON u.user_id = f.user_id
WHERE  f.category_id = @catId
  AND  f.found_id <> @id
  AND  (f.item_name LIKE '%' + @keyword + '%' OR @keyword LIKE '%' + f.item_name + '%')
ORDER BY f.date_found DESC;

--Example: duplicates of Lost report 2 (iPhone 13, category 1)
--DECLARE @id INT = 2, @catId INT = 1, @keyword VARCHAR(100) = 'iPhone 13';
