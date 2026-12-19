-- Removes everything seed-demo-data.sql added: demo customers (Notes starting
-- with "[demo]") and their properties, estimates, jobs, notes and invoices.
-- Real customers are not touched. Document-number counters are left as they
-- are, so numbers stay unique and real records keep their numbers.
--
-- Photo rows on demo jobs are deleted with the job, but their files stay in the
-- Storage bucket. Delete those from the Supabase Storage page if you added any.

do $$
declare
  v_customers uuid[];
begin
  select array_agg("Id") into v_customers from customers where "Notes" like '[demo]%';

  if v_customers is null then
    raise notice 'No demo data found.';
    return;
  end if;

  delete from invoices where "CustomerId" = any(v_customers);
  delete from job_notes where "JobId" in (select "Id" from jobs where "CustomerId" = any(v_customers));
  delete from job_rooms where "JobId" in (select "Id" from jobs where "CustomerId" = any(v_customers));
  delete from jobs where "CustomerId" = any(v_customers);
  delete from estimate_rooms where "EstimateId" in (select "Id" from estimates where "CustomerId" = any(v_customers));
  delete from estimates where "CustomerId" = any(v_customers);
  delete from properties where "CustomerId" = any(v_customers);
  delete from customers where "Id" = any(v_customers);

  raise notice 'Removed % demo customers and everything attached to them.', array_length(v_customers, 1);
end $$;
