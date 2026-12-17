CREATE TABLE public.integration_settings (
 id int PRIMARY KEY CHECK(id=1),
 visitor boolean NOT NULL DEFAULT TRUE, owner_mail boolean NOT NULL DEFAULT TRUE,
 username varchar(39) NOT NULL, visible boolean NOT NULL DEFAULT FALSE,
 heading varchar(200) NOT NULL, summary varchar(500) NOT NULL,
 display_order int NOT NULL DEFAULT 25,
 sync_until bigint NOT NULL DEFAULT 0, manual_after bigint NOT NULL DEFAULT 0
);
INSERT INTO public.integration_settings(id,username,heading,summary)
 VALUES(1,'melvinpmanoj29-netizen','GitHub Activity','Daily contributions on GitHub.');

CREATE TABLE public.enquiry_mail (
 enquiry_id uuid NOT NULL REFERENCES public.contact_messages(id) ON DELETE CASCADE,
 kind varchar(10) NOT NULL CHECK(kind IN ('visitor','owner')),
 state varchar(20) NOT NULL DEFAULT 'Pending' CHECK(state IN ('Pending','Processing','Accepted','Retry scheduled','Failed')),
 attempts int NOT NULL DEFAULT 0, due bigint NOT NULL DEFAULT 0,
 attempted bigint NULL, failure varchar(80) NULL,
 PRIMARY KEY(enquiry_id,kind)
);
CREATE INDEX mail_ready ON public.enquiry_mail(state,due);
CREATE INDEX enquiry_recipient ON public.contact_messages(lower(email),created_at);

CREATE TABLE public.github_import (
 username varchar(39) PRIMARY KEY, account_id varchar(100) NULL,
 stats text NULL, joined_on date NULL, next_year int NULL, reconcile_after bigint NOT NULL DEFAULT 0,
 synced bigint NULL, failure varchar(80) NULL
);
CREATE TABLE public.github_days (
 username varchar(39) NOT NULL REFERENCES public.github_import(username),
 activity_date date NOT NULL, contributions int NOT NULL CHECK(contributions>=0),
 intensity int NOT NULL CHECK(intensity BETWEEN 0 AND 4),
 synced bigint NOT NULL, PRIMARY KEY(username,activity_date)
);
