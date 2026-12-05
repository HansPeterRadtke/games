# Package Validation Tools

Run `RUN_TESTS=1 ./validate_local_packages.sh --plan com.hpr.abilities` to
inspect a read-only source and test coverage plan. With no `--plan`, use an
already licensed Editor and an admitted, exclusively owned native job as
the licensed user. Select distinct package names. Each invocation creates a
fresh project and private evidence directory under TEMP_ROOT and LOG_DIR.
An explicit PROJECT_NAME must not already exist. Existing projects and
results are never reused or removed. Source files and metadata are copied
independently, not linked to the checkout; source hashes are verified.
RUN_TESTS=1 uses the installed bundled Test Framework and official NUnit
EditMode runner, including parameterized cases. Results must contain all
expected cases in the selected assemblies, with no omissions, failures,
skips or duplicate test identities, and a zero native exit status.
The source plan and final receipt preserve exact original file hashes.
Generated metadata additions are allowed only in the private project.
Package demo methods may regenerate scenes and run only in a distinct
private demo project; mutations there are recorded, not exported.
A source plan or synthetic process test is not a native import result.
An Editor pass is not buyer archive acceptance, visual review or permission
to publish. Do not run while the existing license gate is unresolved.
