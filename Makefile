export PATH := $(HOME)/.local/bin:$(PATH)
export DOTNET_CLI_TELEMETRY_OPTOUT := 1
export CHECKPOINT_DISABLE := 1
APP = dotnet bin/Release/net10.0/Portfolio.dll
CS_TARGETS = register-demo change-demo lab-plan lab-up lab-test lab-down report examples
MIXED_TARGETS = feed-demo feed-udp bench story story-routed story-unavailable story-conflict story-no-head
.PHONY: doctor bootstrap cs feed test verify format-check sanitize recompute register-build register-check register-web change-build change-check change-web feed-build feed-check feed-web $(CS_TARGETS) $(MIXED_TARGETS)
.NOTPARALLEL:

doctor:
	bash tools/doctor.sh
bootstrap:
	dotnet restore --locked-mode
	$(MAKE) cs feed register-build change-build feed-build
feed-build: feed
	dotnet restore feed-recovery/app/FeedRecovery.csproj --locked-mode
	dotnet build feed-recovery/app/FeedRecovery.csproj -c Release --no-restore --nologo
feed-web: feed-build
	dotnet feed-recovery/app/bin/Release/net10.0/FeedRecovery.dll serve
feed-check: cs feed-build
	$(APP) feed-check
change-build:
	dotnet restore change-lab/ChangeLab.csproj --locked-mode
	dotnet build change-lab/ChangeLab.csproj -c Release --no-restore --nologo
change-web: change-build
	dotnet change-lab/bin/Release/net10.0/ChangeLab.dll serve
change-check: cs change-build
	$(APP) change-check
register-build:
	dotnet restore register/Register.csproj --locked-mode
	dotnet build register/Register.csproj -c Release --no-restore --nologo
register-web: register-build
	dotnet register/bin/Release/net10.0/Register.dll serve
register-check: cs register-build
	$(APP) register-check
cs:
	dotnet build -c Release --no-restore --nologo
feed:
	cmake -S feed-recovery -B .build -DCMAKE_BUILD_TYPE=Release
	cmake --build .build -j 3
$(CS_TARGETS): cs
	$(APP) $@
$(MIXED_TARGETS): cs feed
	$(APP) $@
test: cs feed
	$(APP) test
format-check:
	dotnet format whitespace --no-restore --verify-no-changes
	dotnet format whitespace register/Register.csproj --no-restore --verify-no-changes
	dotnet format whitespace change-lab/ChangeLab.csproj --no-restore --verify-no-changes
	dotnet format whitespace feed-recovery/app/FeedRecovery.csproj --no-restore --verify-no-changes
	clang-format --dry-run -Werror feed-recovery/*.cpp feed-recovery/*.hpp
	@if command -v terraform >/dev/null; then terraform -chdir=change-lab/infra fmt -recursive -check; else echo 'NOT_RUN terraform fmt · bash tools/terraform.sh'; fi
sanitize:
	cmake -S feed-recovery -B .build/instrumented -DINSTRUMENT=ON -DCMAKE_BUILD_TYPE=Debug
	cmake --build .build/instrumented -j 2
	ctest --test-dir .build/instrumented --output-on-failure
recompute: cs feed
	$(APP) recompute "$(RUN)"
verify: format-check test register-demo register-check change-demo change-check feed-demo feed-udp feed-check story story-unavailable story-conflict story-no-head pause-test report
	$(APP) verify
.PHONY: pause-test
pause-test: cs feed
	bash tools/pause-test.sh
.PHONY: demo
demo: bootstrap register-demo change-demo feed-demo feed-udp story report
	@echo 'Open site/index.html for the case studies. Fresh run directories are listed above.'
