ALTER TABLE public.education
    ADD cgpa decimal(8,2) NULL,
    ADD cgpa_scale decimal(8,2) NOT NULL DEFAULT 10,
    ADD cgpa_semester int NULL,
    ADD show_cgpa boolean NOT NULL DEFAULT false,
    ADD show_cgpa_updated_date boolean NOT NULL DEFAULT false,
    ADD cgpa_updated_at timestamptz NULL;

ALTER TABLE public.education ADD CONSTRAINT education_cgpa_range
    CHECK (cgpa_scale > 0 AND (cgpa IS NULL OR cgpa BETWEEN 0 AND cgpa_scale)
        AND (cgpa_semester IS NULL OR (cgpa IS NOT NULL AND cgpa_semester > 0)));
