SHELL := /usr/bin/env bash
DOTNET ?= $(shell if [ -x "$$HOME/.local/share/mise/dotnet-root/dotnet" ]; then echo "$$HOME/.local/share/mise/dotnet-root/dotnet"; else command -v dotnet; fi)
MOD_CSPROJ := src/QolCraftPlanetCrafter/QolCraftPlanetCrafter.csproj
TEST_CSPROJ := tests/QolCraftPlanetCrafter.Tests/QolCraftPlanetCrafter.Tests.csproj

.PHONY: help format format-check test build verify-and-fix verify package install clean

help:
	@echo "Targets:"
	@echo "  make verify-and-fix  Auto-format + run fast pure-logic unit tests (after every edit)"
	@echo "  make verify          Full gate: format check, warnings-as-errors build, all tests, package check"
	@echo "  make test            Run pure-logic NUnit tests (no game DLLs required)"
	@echo "  make build           Build BepInEx 5 plugin DLL (Release)"
	@echo "  make package         Build verified POSIX zip under dist/"
	@echo "  make install         Install packaged zip into local Planet Crafter BepInEx/plugins/"
	@echo "  make clean           Remove bin/, obj/, dist/"

format:
	@$(DOTNET) format whitespace . --folder --include src/QolCraftPlanetCrafter tests/QolCraftPlanetCrafter.Tests

format-check:
	@$(DOTNET) format whitespace . --folder --include src/QolCraftPlanetCrafter tests/QolCraftPlanetCrafter.Tests --verify-no-changes

test:
	@$(DOTNET) test $(TEST_CSPROJ) --verbosity minimal

build:
	@$(DOTNET) build $(MOD_CSPROJ) -c Release -warnaserror

verify-and-fix:
	@set -euo pipefail; \
	start=$$(date +%s); \
	echo "==> [1/2] format"; \
	$(MAKE) --no-print-directory format; \
	echo "==> [2/2] pure-logic tests"; \
	$(MAKE) --no-print-directory test; \
	echo "verify-and-fix finished in $$(( $$(date +%s) - start ))s (note: does not build engine hooks or launch game; run 'make verify' before done)."

verify:
	@set -euo pipefail; \
	start=$$(date +%s); \
	echo "==> [1/4] format check"; \
	$(MAKE) --no-print-directory format-check; \
	echo "==> [2/4] pure-logic tests"; \
	$(MAKE) --no-print-directory test; \
	echo "==> [3/4] plugin Release build (warnings as errors)"; \
	$(MAKE) --no-print-directory build; \
	echo "==> [4/4] package and zip hygiene check"; \
	bash scripts/package.sh; \
	echo "verify finished in $$(( $$(date +%s) - start ))s"

package: build
	@bash scripts/package.sh

install: package
	@bash scripts/install-local.sh

clean:
	@rm -rf src/QolCraftPlanetCrafter/bin src/QolCraftPlanetCrafter/obj tests/QolCraftPlanetCrafter.Tests/bin tests/QolCraftPlanetCrafter.Tests/obj dist
