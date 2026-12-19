-- Crewbase demo data
-- =================
--
-- Fills one company with realistic customers, estimates, jobs, notes and
-- invoices so every screen has something to show. Dates are relative to the day
-- you run it, so the schedule always has work this week.
--
-- How to run: open the Supabase dashboard, go to SQL Editor, paste this whole
-- file, set v_email below to the email you sign in with, and click Run.
-- Run the migrations first (dotnet ef database update).
--
-- This is a script, not an EF migration, on purpose: a migration would also run
-- against production. It is safe to run twice: the second run does nothing.
-- remove-demo-data.sql takes it all out again.
--
-- Every demo customer's Notes start with "[demo]"; that is how the remove
-- script finds them. Photos are not seeded because they live in Storage.

-- pg_temp functions exist only for this session and vanish when it ends.

create or replace function pg_temp.demo_next(p_company uuid, p_prefix text) returns text
language sql as $$
  insert into company_sequences ("CompanyId", "Prefix", "LastValue")
  values (p_company, p_prefix, 1)
  on conflict ("CompanyId", "Prefix")
  do update set "LastValue" = company_sequences."LastValue" + 1
  returning p_prefix || '-' || lpad("LastValue"::text, 4, '0');
$$;

-- A customer with one property. Returns the property id.
create or replace function pg_temp.demo_customer(
  p_company uuid, p_first text, p_last text, p_phone text, p_email text,
  p_street text, p_city text, p_state text, p_zip text, p_access text,
  p_notes text, p_at timestamptz) returns uuid
language plpgsql as $$
declare
  v_customer uuid := gen_random_uuid();
  v_property uuid := gen_random_uuid();
begin
  insert into customers ("Id", "CompanyId", "FirstName", "LastName", "Phone", "Email", "Notes", "CreatedAt", "UpdatedAt")
  values (v_customer, p_company, p_first, p_last, p_phone, p_email,
          '[demo]' || coalesce(' ' || p_notes, ''), p_at, p_at);

  insert into properties ("Id", "CustomerId", "StreetAddress", "City", "State", "PostalCode", "AccessNotes", "CreatedAt", "UpdatedAt")
  values (v_property, v_customer, p_street, p_city, p_state, p_zip, p_access, p_at, p_at);

  return v_property;
end $$;

-- An extra property for an existing customer (found through one of theirs).
create or replace function pg_temp.demo_property(
  p_sibling uuid, p_street text, p_city text, p_state text, p_zip text, p_access text, p_at timestamptz) returns uuid
language plpgsql as $$
declare v_property uuid := gen_random_uuid();
begin
  insert into properties ("Id", "CustomerId", "StreetAddress", "City", "State", "PostalCode", "AccessNotes", "CreatedAt", "UpdatedAt")
  select v_property, "CustomerId", p_street, p_city, p_state, p_zip, p_access, p_at, p_at
  from properties where "Id" = p_sibling;
  return v_property;
end $$;

-- An estimate priced the way the API prices one (ADR-014): area on dimensions
-- rounded up to whole feet, plus waste, times the labor and material rates.
-- p_rooms: [{name, l, w, waste, labor, material, flooring, work, install, finish, notes}]
-- Status: 1 Draft, 2 Sent, 3 Accepted, 4 Rejected, 5 Expired.
create or replace function pg_temp.demo_estimate(
  p_company uuid, p_property uuid, p_status int, p_tax_rate numeric,
  p_rooms jsonb, p_notes text, p_at timestamptz) returns uuid
language plpgsql as $$
declare
  v_estimate uuid := gen_random_uuid();
  v_labor numeric := 0;
  v_material numeric := 0;
  v_room jsonb;
  v_pos int := 0;
  v_area numeric;
  v_billable numeric;
begin
  insert into estimates ("Id", "CompanyId", "CustomerId", "PropertyId", "EstimateNumber", "Status",
                         "CreatedDate", "ExpirationDate", "LaborSubtotal", "MaterialSubtotal", "TaxRate", "Tax",
                         "Total", "Notes", "UpdatedAt")
  select v_estimate, p_company, "CustomerId", p_property, pg_temp.demo_next(p_company, 'EST'), p_status,
         p_at, p_at + interval '30 days', 0, 0, p_tax_rate, 0, 0, p_notes, p_at
  from properties where "Id" = p_property;

  for v_room in select * from jsonb_array_elements(p_rooms) loop
    v_area := ceil((v_room->>'l')::numeric) * ceil((v_room->>'w')::numeric);
    v_billable := v_area * (1 + (v_room->>'waste')::numeric / 100);
    v_labor := v_labor + v_billable * (v_room->>'labor')::numeric;
    v_material := v_material + v_billable * (v_room->>'material')::numeric;

    insert into estimate_rooms ("Id", "EstimateId", "Name", "LengthFeet", "WidthFeet", "WastePercentage",
                                "SquareFeet", "BillableSquareFeet", "LaborRatePerSqFt", "MaterialRatePerSqFt",
                                "FlooringType", "WorkType", "InstallationMethod", "FinishType", "Notes", "Position")
    values (gen_random_uuid(), v_estimate, v_room->>'name', (v_room->>'l')::numeric, (v_room->>'w')::numeric,
            (v_room->>'waste')::numeric, v_area, v_billable, (v_room->>'labor')::numeric,
            (v_room->>'material')::numeric, (v_room->>'flooring')::int, (v_room->>'work')::int,
            (v_room->>'install')::int, (v_room->>'finish')::int, v_room->>'notes', v_pos);
    v_pos := v_pos + 1;
  end loop;

  update estimates
  set "LaborSubtotal" = v_labor,
      "MaterialSubtotal" = v_material,
      "Tax" = (v_labor + v_material) * p_tax_rate / 100,
      "Total" = (v_labor + v_material) * (1 + p_tax_rate / 100)
  where "Id" = v_estimate;

  return v_estimate;
end $$;

-- A job from an accepted estimate, with the estimate's rooms copied over.
-- Status: 1 Scheduled, 2 InProgress, 3 Waiting, 4 Completed, 5 Cancelled.
create or replace function pg_temp.demo_job(
  p_estimate uuid, p_status int, p_start timestamptz, p_end timestamptz,
  p_actual_start timestamptz, p_actual_end timestamptz,
  p_internal text, p_customer_notes text, p_at timestamptz) returns uuid
language plpgsql as $$
declare v_job uuid := gen_random_uuid();
begin
  update estimates set "Status" = 3 where "Id" = p_estimate;

  insert into jobs ("Id", "CompanyId", "CustomerId", "PropertyId", "EstimateId", "JobNumber", "Status",
                    "ScheduledStart", "ScheduledEnd", "ActualStart", "ActualEnd",
                    "Description", "InternalNotes", "CustomerNotes", "CreatedAt", "UpdatedAt")
  select v_job, e."CompanyId", e."CustomerId", e."PropertyId", e."Id", pg_temp.demo_next(e."CompanyId", 'JOB'),
         p_status, p_start, p_end, p_actual_start, p_actual_end,
         e."Notes", p_internal, p_customer_notes, p_at, coalesce(p_actual_end, p_actual_start, p_at)
  from estimates e where e."Id" = p_estimate;

  insert into job_rooms ("Id", "JobId", "Name", "SquareFeet", "BillableSquareFeet", "FlooringType",
                         "WorkType", "InstallationMethod", "FinishType", "Notes", "Position")
  select gen_random_uuid(), v_job, "Name", "SquareFeet", "BillableSquareFeet", "FlooringType",
         "WorkType", "InstallationMethod", "FinishType", "Notes", "Position"
  from estimate_rooms where "EstimateId" = p_estimate;

  return v_job;
end $$;

create or replace function pg_temp.demo_note(p_job uuid, p_author uuid, p_text text, p_at timestamptz) returns void
language sql as $$
  insert into job_notes ("Id", "CompanyId", "JobId", "AuthorUserId", "Text", "CreatedAt")
  select gen_random_uuid(), "CompanyId", p_job, p_author, p_text, p_at from jobs where "Id" = p_job;
$$;

-- Status: 1 Draft, 2 Sent, 3 PartiallyPaid, 4 Paid, 5 Void.
create or replace function pg_temp.demo_invoice(
  p_job uuid, p_status int, p_amount_paid numeric, p_due date, p_paid date,
  p_sent timestamptz, p_notes text, p_at timestamptz) returns void
language sql as $$
  insert into invoices ("Id", "CompanyId", "JobId", "CustomerId", "InvoiceNumber", "Status", "Amount",
                        "AmountPaid", "DueDate", "PaidDate", "SentAt", "Notes", "CreatedAt", "UpdatedAt")
  select gen_random_uuid(), j."CompanyId", j."Id", j."CustomerId", pg_temp.demo_next(j."CompanyId", 'INV'),
         p_status, round(e."Total", 2),
         case when p_status = 4 then round(e."Total", 2) else coalesce(p_amount_paid, 0) end,
         p_due, p_paid, p_sent, p_notes, p_at, coalesce(p_sent, p_at)
  from jobs j join estimates e on e."Id" = j."EstimateId"
  where j."Id" = p_job;
$$;

do $$
declare
  -- >>> Set this to the email you sign in to Crewbase with. <<<
  -- Left empty, the script uses your only company, and stops if there are several.
  v_email text := '';

  v_company uuid;
  v_user uuid;
  v_tz text;
  v_today date;
  v_now timestamptz := now();
  p uuid; p2 uuid; e uuid; j uuid;

  -- Room templates. flooring: 1 solid, 2 engineered, 3 existing. work: 1 install,
  -- 2 refinish, 3 repair, 4 screen & recoat, 5 removal. install: 1 nail, 2 glue,
  -- 3 floating, 4 existing. finish: 1 water, 2 oil, 3 unfinished, 4 prefinished.
  r_living jsonb := '{"name":"Living Room","l":18.5,"w":14,"waste":10,"labor":3.75,"material":6.40,"flooring":1,"work":1,"install":1,"finish":4}';
  r_dining jsonb := '{"name":"Dining Room","l":13,"w":11.5,"waste":10,"labor":3.75,"material":6.40,"flooring":1,"work":1,"install":1,"finish":4}';
  r_hall   jsonb := '{"name":"Hallway","l":22,"w":4,"waste":12,"labor":4.25,"material":6.40,"flooring":1,"work":1,"install":1,"finish":4,"notes":"Transition strip at the kitchen tile"}';
  r_bed    jsonb := '{"name":"Primary Bedroom","l":16,"w":13.5,"waste":8,"labor":3.50,"material":5.10,"flooring":2,"work":1,"install":3,"finish":4}';
  r_bed2   jsonb := '{"name":"Guest Bedroom","l":12,"w":11,"waste":8,"labor":3.50,"material":5.10,"flooring":2,"work":1,"install":3,"finish":4}';
  r_ref    jsonb := '{"name":"Family Room","l":20,"w":16,"waste":0,"labor":3.25,"material":0.85,"flooring":3,"work":2,"install":4,"finish":1,"notes":"Pet stains near the slider; may need board replacement"}';
  r_refk   jsonb := '{"name":"Kitchen","l":14,"w":12,"waste":0,"labor":3.25,"material":0.85,"flooring":3,"work":2,"install":4,"finish":2}';
  r_stairs jsonb := '{"name":"Stairs (13 treads)","l":13,"w":3.5,"waste":0,"labor":9.50,"material":2.00,"flooring":3,"work":2,"install":4,"finish":1,"notes":"Hand-sand the risers"}';
  r_recoat jsonb := '{"name":"Open Living/Dining","l":28,"w":18,"waste":0,"labor":1.35,"material":0.40,"flooring":3,"work":4,"install":4,"finish":1}';
  r_repair jsonb := '{"name":"Entry","l":8,"w":6,"waste":15,"labor":8.00,"material":7.25,"flooring":1,"work":3,"install":1,"finish":3,"notes":"Water damage by the front door; weave in new boards"}';
  r_glue   jsonb := '{"name":"Basement Office","l":15,"w":12,"waste":10,"labor":4.00,"material":5.60,"flooring":2,"work":1,"install":2,"finish":4}';
begin
  -- Find the company.
  if v_email <> '' then
    select u."CompanyId", u."Id" into v_company, v_user from users u where lower(u."Email") = lower(v_email);
    if v_company is null then
      raise exception 'No Crewbase user with email %. Sign in to the app once first, or check the address.', v_email;
    end if;
  else
    if (select count(*) from companies) <> 1 then
      raise exception 'There are % companies. Set v_email at the top of the DO block to pick yours.',
        (select count(*) from companies);
    end if;
    select "Id" into v_company from companies;
    select "Id" into v_user from users where "CompanyId" = v_company order by "CreatedAt" limit 1;
  end if;

  if v_user is null then
    raise exception 'The company has no users yet. Sign in to the app once first.';
  end if;

  if exists (select 1 from customers where "CompanyId" = v_company and "Notes" like '[demo]%') then
    raise notice 'Demo data is already there. Run remove-demo-data.sql first to start over.';
    return;
  end if;

  -- Scheduling needs a time zone (ADR-012). Only fill it in if it's blank.
  select nullif("TimeZoneId", '') into v_tz from companies where "Id" = v_company;
  if v_tz is null then
    v_tz := 'America/New_York';
    update companies set "TimeZoneId" = v_tz where "Id" = v_company;
    raise notice 'The company had no time zone; set it to %.', v_tz;
  end if;

  v_today := (v_now at time zone v_tz)::date;

  -- ---------------------------------------------------------------- Paid
  p := pg_temp.demo_customer(v_company, 'Ana', 'Ruiz', '(555) 201-4410', 'ana.ruiz@example.com',
        '48 Willow Bend Dr', 'Springfield', 'IL', '62704', 'Garage code 4417', 'Referred by the Parks', v_now - interval '70 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_living, r_dining, r_hall),
        'Red oak 3/4" x 3-1/4", natural. Remove carpet first.', v_now - interval '68 days');
  j := pg_temp.demo_job(e, 4,
        ((v_today - 45) + time '08:00') at time zone v_tz, ((v_today - 42) + time '17:00') at time zone v_tz,
        ((v_today - 45) + time '08:10') at time zone v_tz, ((v_today - 42) + time '16:20') at time zone v_tz,
        null, 'Please keep the dog gate closed.', v_now - interval '60 days');
  perform pg_temp.demo_note(j, v_user, 'Carpet and pad out, subfloor is solid. Starting install tomorrow.', ((v_today - 45) + time '15:30') at time zone v_tz);
  perform pg_temp.demo_note(j, v_user, 'Walkthrough done, customer happy. Left 2 boxes of extra flooring in the garage.', ((v_today - 42) + time '16:15') at time zone v_tz);
  perform pg_temp.demo_invoice(j, 4, null, v_today - 12, v_today - 15, ((v_today - 41) + time '10:00') at time zone v_tz,
        'Paid by check #1182.', ((v_today - 42) + time '17:00') at time zone v_tz);

  -- ------------------------------------------------- Overdue (sent, past due)
  p := pg_temp.demo_customer(v_company, 'Mike', 'Alvarez', '(555) 388-0921', 'malvarez@example.com',
        '1207 Ridgeview Ct', 'Chatham', 'IL', '62629', null, null, v_now - interval '60 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_ref, r_refk, r_stairs),
        'Sand to bare wood, one coat sealer, two coats Bona Traffic HD satin.', v_now - interval '55 days');
  j := pg_temp.demo_job(e, 4,
        ((v_today - 38) + time '08:00') at time zone v_tz, ((v_today - 36) + time '17:00') at time zone v_tz,
        ((v_today - 38) + time '08:05') at time zone v_tz, ((v_today - 36) + time '15:45') at time zone v_tz,
        'Customer slow to pay last time; follow up at 30 days.', null, v_now - interval '45 days');
  perform pg_temp.demo_note(j, v_user, 'Replaced 6 boards by the slider (pet damage). Logged as part of the original scope.', ((v_today - 38) + time '14:00') at time zone v_tz);
  perform pg_temp.demo_invoice(j, 2, null, v_today - 9, null, ((v_today - 36) + time '18:00') at time zone v_tz,
        'Net 30. Reminder sent once by text.', ((v_today - 36) + time '17:30') at time zone v_tz);

  -- --------------------------------------------------------- Partially paid
  p := pg_temp.demo_customer(v_company, 'Linda', 'Park', '(555) 640-7733', 'linda.park@example.com',
        '22 Orchard Ln', 'Springfield', 'IL', '62711', 'Lockbox on the side door: 0921', null, v_now - interval '40 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_bed, r_bed2, r_hall),
        'Engineered white oak, floating over underlayment.', v_now - interval '35 days');
  j := pg_temp.demo_job(e, 4,
        ((v_today - 14) + time '08:00') at time zone v_tz, ((v_today - 12) + time '17:00') at time zone v_tz,
        ((v_today - 14) + time '08:00') at time zone v_tz, ((v_today - 12) + time '14:30') at time zone v_tz,
        null, null, v_now - interval '25 days');
  perform pg_temp.demo_invoice(j, 3, 3000, v_today + 16, null, ((v_today - 12) + time '16:00') at time zone v_tz,
        '50% deposit received; balance on completion.', ((v_today - 12) + time '15:00') at time zone v_tz);

  -- ----------------------------------------------------- Sent, not yet due
  p := pg_temp.demo_customer(v_company, 'Sarah', 'Johnson', '(555) 123-4567', 'sarah.johnson@example.com',
        '123 Oak St', 'Springfield', 'IL', '62704', 'Side gate; doorbell is broken, please call', 'Has a second property (rental)', v_now - interval '30 days');
  p2 := pg_temp.demo_property(p, '9 Maple Ave, Unit B', 'Springfield', 'IL', '62702', 'Tenant: call 24h ahead', v_now - interval '30 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_living, r_dining),
        'Hickory, wire-brushed. Customer picked "Saddle" stain.', v_now - interval '28 days');
  j := pg_temp.demo_job(e, 4,
        ((v_today - 6) + time '08:00') at time zone v_tz, ((v_today - 5) + time '17:00') at time zone v_tz,
        ((v_today - 6) + time '08:20') at time zone v_tz, ((v_today - 5) + time '16:00') at time zone v_tz,
        null, null, v_now - interval '20 days');
  perform pg_temp.demo_note(j, v_user, 'Moved the piano with the customer''s movers. All furniture back in place.', ((v_today - 5) + time '15:50') at time zone v_tz);
  perform pg_temp.demo_invoice(j, 2, null, v_today + 25, null, ((v_today - 5) + time '18:00') at time zone v_tz,
        'Net 30.', ((v_today - 5) + time '17:30') at time zone v_tz);
  -- A draft estimate for the rental.
  perform pg_temp.demo_estimate(v_company, p2, 1, 6.25, jsonb_build_array(r_recoat),
        'Screen and recoat between tenants.', v_now - interval '2 days');

  -- ---------------------------------------- Completed, waiting to be invoiced
  p := pg_temp.demo_customer(v_company, 'Tom', 'Becker', '(555) 712-3380', 'tbecker@example.com',
        '506 Lakeshore Dr', 'Springfield', 'IL', '62712', null, null, v_now - interval '20 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_repair, r_recoat),
        'Repair the entry and recoat the main floor so it blends.', v_now - interval '18 days');
  j := pg_temp.demo_job(e, 4,
        ((v_today - 2) + time '08:00') at time zone v_tz, ((v_today - 1) + time '15:00') at time zone v_tz,
        ((v_today - 2) + time '08:10') at time zone v_tz, ((v_today - 1) + time '13:40') at time zone v_tz,
        null, null, v_now - interval '10 days');
  perform pg_temp.demo_note(j, v_user, 'Entry boards woven in, color match is close. Recoat done; no foot traffic until tomorrow 6pm.', ((v_today - 1) + time '13:30') at time zone v_tz);

  -- ----------------------------------------------------------- In progress
  p := pg_temp.demo_customer(v_company, 'David', 'Chen', '(555) 904-2266', 'dchen@example.com',
        '77 Prairie Crossing', 'Rochester', 'IL', '62563', 'Park on the street, not the driveway', null, v_now - interval '25 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_living, r_hall, r_bed),
        'Solid maple downstairs, engineered upstairs.', v_now - interval '21 days');
  j := pg_temp.demo_job(e, 2,
        ((v_today - 1) + time '08:00') at time zone v_tz, ((v_today + 1) + time '17:00') at time zone v_tz,
        ((v_today - 1) + time '07:55') at time zone v_tz, null,
        'Bring the long nailer; the hallway is 22 ft.', null, v_now - interval '12 days');
  perform pg_temp.demo_note(j, v_user, 'Day 1: living room done. Found a squeaky joist by the stairs, added screws from below.', ((v_today - 1) + time '16:45') at time zone v_tz);
  perform pg_temp.demo_note(j, v_user, 'Day 2: starting the hallway.', (v_today + time '08:15') at time zone v_tz);

  -- -------------------------------------------------- Waiting (on hold)
  p := pg_temp.demo_customer(v_company, 'Rachel', 'Nguyen', '(555) 455-1092', 'rachel.n@example.com',
        '310 Elm St', 'Springfield', 'IL', '62702', null, null, v_now - interval '22 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_glue),
        'Glue-down engineered over concrete. Moisture test required.', v_now - interval '19 days');
  j := pg_temp.demo_job(e, 3,
        ((v_today - 3) + time '08:00') at time zone v_tz, ((v_today + 2) + time '17:00') at time zone v_tz,
        ((v_today - 3) + time '08:30') at time zone v_tz, null,
        null, null, v_now - interval '14 days');
  perform pg_temp.demo_note(j, v_user, 'Moisture reading 4.8 lbs, over the adhesive spec. Running a dehumidifier; retest in 3 days.', ((v_today - 3) + time '11:00') at time zone v_tz);

  -- ------------------------------------------------ Scheduled this week
  p := pg_temp.demo_customer(v_company, 'Emily', 'Carter', '(555) 233-8814', 'emily.carter@example.com',
        '4 Brookside Pl', 'Sherman', 'IL', '62684', 'Two cats; keep the bedroom doors shut', null, v_now - interval '15 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_ref, r_stairs),
        'Refinish, Jacobean stain, satin.', v_now - interval '12 days');
  perform pg_temp.demo_job(e, 1,
        ((v_today + 2) + time '08:00') at time zone v_tz, ((v_today + 4) + time '16:00') at time zone v_tz,
        null, null, 'Stain sample approved by text.', null, v_now - interval '8 days');

  -- -------------------------------------------------- Scheduled next week
  p := pg_temp.demo_customer(v_company, 'Chris', 'Patel', '(555) 870-5521', 'cpatel@example.com',
        '1500 Old Mill Rd', 'Springfield', 'IL', '62707', null, 'Commercial: small dental office', v_now - interval '12 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_recoat),
        'After-hours screen and recoat, office closed Saturday.', v_now - interval '9 days');
  perform pg_temp.demo_job(e, 1,
        ((v_today + 8) + time '07:00') at time zone v_tz, ((v_today + 8) + time '15:00') at time zone v_tz,
        null, null, 'Front desk key from Dr. Patel on Friday.', null, v_now - interval '5 days');

  -- ------------------------------------------------- Accepted, not scheduled
  p := pg_temp.demo_customer(v_company, 'Jason', 'Lee', '(555) 619-0047', 'jason.lee@example.com',
        '88 Cedar Ridge Dr', 'Chatham', 'IL', '62629', null, null, v_now - interval '6 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_bed, r_bed2),
        'Customer wants it done before the holidays.', v_now - interval '4 days');
  perform pg_temp.demo_job(e, 1, null, null, null, null, null, null, v_now - interval '1 day');

  -- ------------------------------------------------------------ Cancelled
  p := pg_temp.demo_customer(v_company, 'Brian', 'Scott', '(555) 302-6618', null,
        '19 Sunset Blvd', 'Springfield', 'IL', '62704', null, 'Sold the house', v_now - interval '50 days');
  e := pg_temp.demo_estimate(v_company, p, 3, 6.25, jsonb_build_array(r_living),
        null, v_now - interval '48 days');
  perform pg_temp.demo_job(e, 5, null, null, null, null, 'Cancelled: house sold before the start date.', null, v_now - interval '40 days');

  -- ------------------------------------------------- Estimates only
  p := pg_temp.demo_customer(v_company, 'Olivia', 'Brooks', '(555) 547-2290', 'olivia.brooks@example.com',
        '61 Heritage Way', 'Springfield', 'IL', '62711', null, null, v_now - interval '5 days');
  perform pg_temp.demo_estimate(v_company, p, 2, 6.25, jsonb_build_array(r_living, r_dining, r_hall, r_bed),
        'Whole first floor. Sent Monday; follow up Friday.', v_now - interval '4 days');

  p := pg_temp.demo_customer(v_company, 'Greg', 'Wilson', '(555) 778-1035', 'gwilson@example.com',
        '230 Spring Creek Rd', 'Rochester', 'IL', '62563', null, null, v_now - interval '1 day');
  perform pg_temp.demo_estimate(v_company, p, 1, 6.25, jsonb_build_array(r_refk),
        'Measured today; waiting on finish choice.', v_now - interval '1 day');

  p := pg_temp.demo_customer(v_company, 'Kevin', 'Hall', '(555) 390-4471', null,
        '7 Fox Run', 'Sherman', 'IL', '62684', null, 'Went with a cheaper quote', v_now - interval '35 days');
  perform pg_temp.demo_estimate(v_company, p, 4, 6.25, jsonb_build_array(r_living, r_bed),
        null, v_now - interval '33 days');

  raise notice 'Demo data added: 14 customers, 15 estimates, 11 jobs, 4 invoices (time zone %).', v_tz;
end $$;
