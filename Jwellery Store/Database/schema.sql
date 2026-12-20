-- ============================================================================
-- Neon PostgreSQL Schema - Role Master, Users & Dynamic Menu Access System
-- Run this directly in your Neon SQL Editor (safe to re-run).
-- Zero demo user accounts are seeded.
-- ============================================================================

-- 1. Role Master Table
CREATE TABLE IF NOT EXISTS roles (
    id              SERIAL PRIMARY KEY,
    role_name       VARCHAR(50)  NOT NULL UNIQUE,
    description     VARCHAR(200),
    is_active       BOOLEAN      NOT NULL DEFAULT TRUE,
    created_at_utc  TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

INSERT INTO roles (role_name, description) VALUES
    ('Admin',    'Store owner / full administrative access'),
    ('Staff',    'Showroom staff & HRMS portal access'),
    ('Customer', 'Storefront customer access')
ON CONFLICT (role_name) DO NOTHING;

-- 2. Users Table (mapped to Role Master via role_id FK)
CREATE TABLE IF NOT EXISTS users (
    id              SERIAL PRIMARY KEY,
    full_name       VARCHAR(120) NOT NULL,
    email           VARCHAR(150) NOT NULL UNIQUE,
    phone           VARCHAR(30)  NOT NULL DEFAULT '',
    address         VARCHAR(300),
    password_hash   TEXT         NOT NULL,
    role_id         INT          NOT NULL REFERENCES roles(id) ON DELETE RESTRICT,
    is_active       BOOLEAN      NOT NULL DEFAULT TRUE,
    created_at_utc  TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_users_email ON users (LOWER(email));
CREATE INDEX IF NOT EXISTS idx_users_role_id ON users (role_id);

-- 3. Main Menu Master Table
CREATE TABLE IF NOT EXISTS main_menus (
    id              SERIAL PRIMARY KEY,
    menu_name       VARCHAR(100) NOT NULL UNIQUE,
    icon            VARCHAR(60)  NOT NULL DEFAULT 'grid',
    route           VARCHAR(200),
    display_order   INT          NOT NULL DEFAULT 1,
    is_active       BOOLEAN      NOT NULL DEFAULT TRUE,
    created_at_utc  TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- 4. Sub Menu Master Table (mapped to main_menus via main_menu_id FK)
CREATE TABLE IF NOT EXISTS sub_menus (
    id              SERIAL PRIMARY KEY,
    main_menu_id    INT          NOT NULL REFERENCES main_menus(id) ON DELETE CASCADE,
    sub_menu_name   VARCHAR(120) NOT NULL,
    icon            VARCHAR(60)  NOT NULL DEFAULT 'circle',
    route           VARCHAR(200) NOT NULL UNIQUE,
    display_order   INT          NOT NULL DEFAULT 1,
    is_active       BOOLEAN      NOT NULL DEFAULT TRUE,
    created_at_utc  TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_sub_menu_parent_name UNIQUE (main_menu_id, sub_menu_name)
);

CREATE INDEX IF NOT EXISTS idx_sub_menus_main_id ON sub_menus (main_menu_id);

-- 5. Role Menu Access Mapping Table (maps roles -> main_menus / sub_menus with CRUD flags)
CREATE TABLE IF NOT EXISTS role_menu_access (
    id              SERIAL PRIMARY KEY,
    role_id         INT          NOT NULL REFERENCES roles(id) ON DELETE CASCADE,
    main_menu_id    INT          NOT NULL REFERENCES main_menus(id) ON DELETE CASCADE,
    sub_menu_id     INT          REFERENCES sub_menus(id) ON DELETE CASCADE,
    can_view        BOOLEAN      NOT NULL DEFAULT TRUE,
    can_create      BOOLEAN      NOT NULL DEFAULT FALSE,
    can_edit        BOOLEAN      NOT NULL DEFAULT FALSE,
    can_delete      BOOLEAN      NOT NULL DEFAULT FALSE,
    created_at_utc  TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_role_menu_access UNIQUE NULLS NOT DISTINCT (role_id, main_menu_id, sub_menu_id)
);

CREATE INDEX IF NOT EXISTS idx_role_menu_access_role ON role_menu_access (role_id);

-- ============================================================================
-- Seed Default Main Menus, Sub Menus & Initial Role Access
-- ============================================================================

INSERT INTO main_menus (menu_name, icon, route, display_order) VALUES
    ('Dashboard',         'home',     '/dashboard', 1),
    ('Access & Settings', 'shield',   NULL,         2),
    ('Jewelry Store',     'gem',      NULL,         3),
    ('Staff HRMS',        'users',    NULL,         4)
ON CONFLICT (menu_name) DO NOTHING;

INSERT INTO sub_menus (main_menu_id, sub_menu_name, icon, route, display_order) VALUES
    ((SELECT id FROM main_menus WHERE menu_name = 'Access & Settings'), 'User Management',     'user-plus', '/admin/users',          1),
    ((SELECT id FROM main_menus WHERE menu_name = 'Access & Settings'), 'User Roles',          'badge',     '/admin/roles',          2),
    ((SELECT id FROM main_menus WHERE menu_name = 'Access & Settings'), 'Main Menus',          'folder',    '/admin/main-menus',     3),
    ((SELECT id FROM main_menus WHERE menu_name = 'Access & Settings'), 'Sub Menus',           'list',      '/admin/sub-menus',      4),
    ((SELECT id FROM main_menus WHERE menu_name = 'Access & Settings'), 'Role Menu Access',    'lock',      '/admin/menu-access',    5),

    ((SELECT id FROM main_menus WHERE menu_name = 'Jewelry Store'),     'Daily Metal Rates',   'trending',  '/store/metal-rates',    1),
    ((SELECT id FROM main_menus WHERE menu_name = 'Jewelry Store'),     'Jewelry Inventory',   'box',       '/store/products',       2),
    ((SELECT id FROM main_menus WHERE menu_name = 'Jewelry Store'),     'Customer Orders',     'bag',       '/store/orders',         3),
    ((SELECT id FROM main_menus WHERE menu_name = 'Jewelry Store'),     'Appointments',        'calendar',  '/store/appointments',   4),

    ((SELECT id FROM main_menus WHERE menu_name = 'Staff HRMS'),        'Employees',           'id-card',   '/hrms/employees',       1),
    ((SELECT id FROM main_menus WHERE menu_name = 'Staff HRMS'),        'Attendance & Shifts', 'clock',     '/hrms/attendance',      2),
    ((SELECT id FROM main_menus WHERE menu_name = 'Staff HRMS'),        'Leave Requests',      'file',      '/hrms/leaves',          3),
    ((SELECT id FROM main_menus WHERE menu_name = 'Staff HRMS'),        'Payroll & Commissions','wallet',   '/hrms/payroll',         4)
ON CONFLICT (route) DO NOTHING;

-- Grant Admin full CRUD access to top-level Dashboard (sub_menu_id IS NULL)
INSERT INTO role_menu_access (role_id, main_menu_id, sub_menu_id, can_view, can_create, can_edit, can_delete)
SELECT r.id, m.id, NULL, TRUE, TRUE, TRUE, TRUE
FROM roles r
CROSS JOIN main_menus m
WHERE r.role_name = 'Admin' AND m.route IS NOT NULL
ON CONFLICT (role_id, main_menu_id, sub_menu_id) DO NOTHING;

-- Grant Admin full CRUD access to all Sub Menus
INSERT INTO role_menu_access (role_id, main_menu_id, sub_menu_id, can_view, can_create, can_edit, can_delete)
SELECT r.id, s.main_menu_id, s.id, TRUE, TRUE, TRUE, TRUE
FROM roles r
CROSS JOIN sub_menus s
WHERE r.role_name = 'Admin'
ON CONFLICT (role_id, main_menu_id, sub_menu_id) DO NOTHING;

-- Grant Staff starter access (Dashboard + HRMS self-service + Store Orders/Appointments view)
INSERT INTO role_menu_access (role_id, main_menu_id, sub_menu_id, can_view, can_create, can_edit, can_delete)
SELECT r.id, m.id, NULL, TRUE, FALSE, FALSE, FALSE
FROM roles r
CROSS JOIN main_menus m
WHERE r.role_name = 'Staff' AND m.route = '/dashboard'
ON CONFLICT (role_id, main_menu_id, sub_menu_id) DO NOTHING;

INSERT INTO role_menu_access (role_id, main_menu_id, sub_menu_id, can_view, can_create, can_edit, can_delete)
SELECT r.id, s.main_menu_id, s.id, TRUE,
       CASE WHEN s.route IN ('/hrms/attendance', '/hrms/leaves') THEN TRUE ELSE FALSE END,
       FALSE, FALSE
FROM roles r
CROSS JOIN sub_menus s
WHERE r.role_name = 'Staff'
  AND s.route IN ('/hrms/attendance', '/hrms/leaves', '/hrms/payroll', '/store/orders', '/store/appointments')
ON CONFLICT (role_id, main_menu_id, sub_menu_id) DO NOTHING;
