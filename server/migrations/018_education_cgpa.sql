ALTER TABLE dbo.education
    ADD cgpa decimal(8,2) NULL,
    cgpa_scale decimal(8,2) NOT NULL DEFAULT 10,
    cgpa_semester int NULL,
    show_cgpa bit NOT NULL DEFAULT 0,
    show_cgpa_updated_date bit NOT NULL DEFAULT 0,
    cgpa_updated_at datetime2 NULL,
    CONSTRAINT education_cgpa_range
    CHECK (cgpa_scale > 0 AND (cgpa IS NULL OR cgpa BETWEEN 0 AND cgpa_scale)
        AND (cgpa_semester IS NULL OR (cgpa IS NOT NULL AND cgpa_semester > 0)));
