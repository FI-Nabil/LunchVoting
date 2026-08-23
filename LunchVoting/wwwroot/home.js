function HomeViewModel() {
    const self = this;
    self.isLoggedIn = ko.observable(false);
    self.phoneNumber = ko.observable("");
    self.sessionName = ko.observable("");
    self.durationMinutes = ko.observable("60");
    self.customDuration = ko.observable("");
    self.joinCodeInput = ko.observable("");
    self.createdSession = ko.observable(null);
    self.manageLink = ko.observable("");
    self.mySessions = ko.observableArray([]);
    self.globalPendingInvites = ko.observableArray([]);
    self.isRecurring = ko.observable(false);
    self.selectedDays = ko.observableArray([]); 
    self.scheduledTime = ko.observable("10:00");
    self.myTeamSchedules = ko.observableArray([]);
    self.scheduleStartDate = ko.observable(new Date().toISOString().split('T')[0]); 
    self.scheduleEndDate = ko.observable(""); 
    self.editingScheduleId = ko.observable(null); 

    
    self.currentPage = ko.observable(1);
    self.pageSize = 5;
    
    self.totalPages = ko.pureComputed(function () {
        return Math.ceil(self.mySessions().length / self.pageSize) || 1;
    });

    self.pagedSessions = ko.pureComputed(function () {
        var start = (self.currentPage() - 1) * self.pageSize;
        return self.mySessions().slice(start, start + self.pageSize);
    });

    self.prevPage = function () {
        if (self.currentPage() > 1) {
            self.currentPage(self.currentPage() - 1);
        }
    };

    self.nextPage = function () {
        if (self.currentPage() < self.totalPages()) {
            self.currentPage(self.currentPage() + 1);
        }
    };

    
    ko.computed(function () {
        var total = self.totalPages();
        if (self.currentPage() > total) {
            self.currentPage(total);
        }
    });

    self.editingSession = ko.observable(null);
    self.editSessionName = ko.observable("");
    self.editTimeAction = ko.observable("add");
    self.editTimeAmount = ko.observable("5");
    self.editCustomMinutes = ko.observable("");

    self.startEdit = function (session) {
        self.editSessionName(session.name);
        self.editTimeAction("add");
        self.editTimeAmount("5");
        self.editCustomMinutes("");
        self.editingSession(session);
    };

    self.cancelEdit = function () {
        self.editingSession(null);
    };

    self.saveEdit = function () {
        const session = self.editingSession();
        if (!session) return;

        let cleanedName = (self.editSessionName() || "").replace(/\s+/g, ' ').trim();
        self.editSessionName(cleanedName);

        if (!cleanedName) {
            toastr.error("Session name cannot be empty.");
            return;
        }

        if (cleanedName.length > 32) {
            toastr.error("Session name cannot exceed 32 characters.");
            return;
        }

        const exists = self.mySessions().some(function (s) {
            return s.sessionId !== session.sessionId &&
                   (s.name || "").replace(/\s+/g, ' ').trim().toLowerCase() === cleanedName.toLowerCase();
        });
        if (exists) {
            toastr.error("A session with this name already exists in your history.");
            return;
        }

        $.post('/Sessions/GetStatus', { sessionId: session.sessionId })
            .done(function (status) {
                const expiresAt = new Date(status.expiresAt);
                const now = new Date();

                if (status.isClosed || now > expiresAt) {
                    toastr.error("This session has already expired and cannot be edited.");
                    return;
                }

                let minutes = 0;
                if (self.editTimeAmount() === "custom") {
                    const rawVal = self.editCustomMinutes();
                    const num = Number(rawVal);
                    if (rawVal === "" || isNaN(num) || !Number.isInteger(num) || num <= 0) {
                        toastr.error("Please enter a valid positive whole number of minutes.");
                        return;
                    }
                    minutes = num;
                } else {
                    minutes = parseInt(self.editTimeAmount(), 10);
                }

                if (self.editTimeAction() === "remove") {
                    const newExpiry = new Date(expiresAt.getTime() - minutes * 60000);
                    if (newExpiry < now) {
                        toastr.warning("Removing this much time would expire the session immediately. No changes made.");
                        return;
                    }
                }

                $.post('/Sessions/EditSession', {
                    sessionId: session.sessionId,
                    newName: cleanedName,
                    timeAction: self.editTimeAction(),
                    minutes: minutes
                })
                .done(function () {
                    toastr.success("Session updated successfully!");
                    self.cancelEdit();
                    refreshMySessionsDisplay();
                })
                .fail(function () {
                    toastr.error("Failed to update session.");
                });
            })
            .fail(function () {
                toastr.error("Failed to verify session status.");
            });
    };

    self.deleteSession = function (session) {
        if (!session) return;
        if (confirm("Are you sure you want to delete the session '" + session.name + "'?")) {
            $.post('/Sessions/DeleteSession', { sessionId: session.sessionId })
                .done(function () {
                    toastr.success("Session deleted successfully!");
                    refreshMySessionsDisplay();
                })
                .fail(function (xhr) {
                    toastr.error(xhr.responseText || "Failed to delete session.");
                });
        }
    };

    toastr.options = {
        "positionClass": "toast-center-center",
        "timeOut": "3500"
    };

    self.handleLoginEnterKey = function (data, event) {
        if (event.which === 13) {
            self.login();
        }
        return true;
    };

    self.login = function () {
        const phone = self.phoneNumber() || "";
        if (!phone) return;

        if (phone.includes(' ')) {
            toastr.error("Spaces are not allowed in the phone number.");
            return;
        }

        if (!/^[0-9]*$/.test(phone)) {
            toastr.error("Only digits (0-9) are allowed.");
            return;
        }

        if (phone.length !== 11) {
            toastr.error("Phone number must be exactly 11 digits.");
            return;
        }

        $.post('/Auth/Login', { phoneNumber: phone })
            .done(function () {
                self.isLoggedIn(true);
                toastr.success("Logged in successfully!");
                fetchPendingInvites();
                refreshMySessionsDisplay();
            })
            .fail(function () {
                toastr.error("Failed to log in.");
            });
    };

    self.logout = function () {
        $.post('/Auth/Logout')
            .done(function () {
                self.isLoggedIn(false);
                self.phoneNumber("");
                self.globalPendingInvites.removeAll();
                toastr.success("Logged out successfully!");
            })
            .fail(function () {
                toastr.error("Failed to log out.");
            });
    };

    function refreshMySessionsDisplay() {
        if (!self.isLoggedIn()) return;

        $.get('/Sessions/GetMySessions')
            .done(function (sessions) {
                const viewModels = sessions.map(function (s) {
                    return {
                        sessionId: s.sessionId,
                        joinCode: s.joinCode,
                        name: s.name || "Team Lunch",
                        createdAt: new Date(s.createdAt).toLocaleString(),
                        status: ko.observable("Loading...")
                    };
                });

                self.mySessions(viewModels);
                viewModels.forEach(function (vm) {
                    $.post('/Sessions/GetStatus', { sessionId: vm.sessionId })
                        .done(function (status) {
                            vm.status(status.isClosed ? "Closed" : "Open");
                        })
                        .fail(function () {
                            vm.status("Unknown");
                        });
                });
            })
            .fail(function () {
                toastr.error("Failed to load your session history.");
            });
    }

    function refreshMySchedulesDisplay() {
        if (!self.isLoggedIn()) return;
        $.get('/Sessions/GetMyTeamSchedules')
            .done(function (schedules) {
                self.myTeamSchedules(schedules);
            });
    }

    self.editRecName = ko.observable("");
    self.editRecDays = ko.observableArray([]);
    self.editRecTime = ko.observable("");
    self.editRecStartDate = ko.observable("");
    self.editRecEndDate = ko.observable("");
    self.editRecDuration = ko.observable("");
    self.editRecCustomDuration = ko.observable("");

    self.manageTeamSchedule = function (schedule) {
        window.location.href = 'session.html?code=' + encodeURIComponent(schedule.teamCode);
    };

    self.editTeamSchedule = function (schedule) {
        self.editRecName(schedule.name);
        self.editRecDays(schedule.days.map(d => String(d)));
        self.editRecTime(schedule.startTime);
        self.editRecStartDate(schedule.startDate);
        self.editRecEndDate(schedule.endDate || "");
        self.editingScheduleId(schedule.id);
        
        let dur = schedule.duration;
        if (dur === 30 || dur === 60 || dur === 120 || dur === 240) {
            self.editRecDuration(String(dur));
        } else {
            self.editRecDuration("custom");
            self.editRecCustomDuration(String(dur));
        }
    };

    self.cancelEditTeamSchedule = function() {
        self.editingScheduleId(null);
    };

    self.saveEditedTeamSchedule = function() {
        let name = (self.editRecName() || "").replace(/\s+/g, ' ').trim();
        self.editRecName(name);
        if (!name) {
            toastr.error("Name is mandatory.");
            return;
        }

        let durationToSubmit = self.editRecDuration();
        if (durationToSubmit === "custom") {
            const num = Number(self.editRecCustomDuration());
            if (self.editRecCustomDuration() === "" || isNaN(num) || !Number.isInteger(num) || num <= 0) {
                toastr.error("Please enter a valid positive whole number of minutes.");
                return;
            }
            durationToSubmit = num;
        } else {
            durationToSubmit = parseInt(durationToSubmit, 10);
        }

        if (self.editRecDays().length === 0) {
            toastr.error("Please select at least one day for the schedule.");
            return;
        }
        if (!self.editRecTime()) {
            toastr.error("Please select a start time.");
            return;
        }

        if (self.editRecEndDate()) {
            const startDateStr = self.editRecStartDate();
            const endDateStr = self.editRecEndDate();
            if (startDateStr > endDateStr) {
                toastr.error("The Start Date cannot be later than the End Date.");
                return;
            }
        }

        $.post('/Sessions/UpdateTeamSchedule', {
            id: self.editingScheduleId(),
            name: name,
            days: self.editRecDays(),
            startTime: self.editRecTime(),
            durationMinutes: durationToSubmit,
            startDate: self.editRecStartDate(), 
            endDate: self.editRecEndDate()      
        }, function (data) {
            refreshMySchedulesDisplay();
            self.editingScheduleId(null);
            toastr.success("Recurring Team updated!");
        }).fail(function (xhr) {
            toastr.error(xhr.responseText || "Couldn't update team schedule.");
        });
    };

    self.deleteTeamSchedule = function (schedule) {
        if (confirm("Are you sure you want to delete the recurring team '" + schedule.name + "'?")) {
            $.post('/Sessions/DeleteTeamSchedule', { id: schedule.id })
                .done(function () {
                    toastr.success("Team schedule deleted!");
                    refreshMySchedulesDisplay();
                })
                .fail(function (xhr) {
                    toastr.error(xhr.responseText || "Failed to delete schedule.");
                });
        }
    };

    self.goToMySession = function (session) {
        window.location.href = 'session.html?code=' +
            encodeURIComponent(session.joinCode);
    };

    self.copyJoinCode = function () {
        const session = self.createdSession();
        if (session && session.joinCode) {
            navigator.clipboard.writeText(session.joinCode).then(function () {
                toastr.success("Code copied to clipboard!");
            }).catch(function () {
                toastr.error("Couldn't copy code. Please copy it manually.");
            });
        }
    };

    this.createSession = $.proxy(function () {
        let name = (self.sessionName() || "").replace(/\s+/g, ' ').trim();
        self.sessionName(name);
        if (!name) {
            toastr.error("Name is mandatory.");
            return;
        }

        let durationToSubmit = self.durationMinutes();
        if (durationToSubmit === "custom") {
            const num = Number(self.customDuration());
            if (self.customDuration() === "" || isNaN(num) || !Number.isInteger(num) || num <= 0) {
                toastr.error("Please enter a valid positive whole number of minutes.");
                return;
            }
            durationToSubmit = num;
        } else {
            durationToSubmit = parseInt(durationToSubmit, 10);
        }

        if (self.isRecurring()) {
            
            if (self.selectedDays().length === 0) {
                toastr.error("Please select at least one day for the schedule.");
                return;
            }
            if (!self.scheduledTime()) {
                toastr.error("Please select a start time.");
                return;
            }

            if (self.scheduleEndDate()) {
                const startDateStr = self.scheduleStartDate();
                const endDateStr = self.scheduleEndDate();
                if (startDateStr > endDateStr) {
                    toastr.error("The Start Date cannot be later than the End Date.");
                    return;
                }
            }

            
            $.post('/Sessions/CreateTeamSchedule', {
                name: name,
                days: self.selectedDays(),
                startTime: self.scheduledTime(),
                durationMinutes: durationToSubmit,
                startDate: self.scheduleStartDate(), 
                endDate: self.scheduleEndDate()      
            }, $.proxy(function (data) {
                this.createdSession({ joinCode: data.teamCode }); 
                refreshMySchedulesDisplay();
                self.sessionName("");
                self.selectedDays([]);
                toastr.success("Recurring Team created!");
            }, this)).fail(function (xhr) {
                toastr.error(xhr.responseText || "Couldn't create team schedule.");
            });

        } else {
            
            $.post('/Sessions/CreateSession', { name: name, durationMinutes: durationToSubmit }, $.proxy(function (data) {
                this.createdSession(data);
                refreshMySessionsDisplay();
                self.sessionName("");
                toastr.success("Session created!");
            }, this)).fail(function (xhr) {
                toastr.error(xhr.responseText || "Couldn't create a session.");
            });
        }
    }, this);

    this.goToCreatedSession = $.proxy(function () {
        const session = this.createdSession();
        if (!session) return;

        window.location.href = 'session.html?code=' +
            encodeURIComponent(session.joinCode);
    }, this);

    this.joinSession = $.proxy(function () {
        const code = this.joinCodeInput().trim();
        if (!code) return;

        $.post('/Sessions/JoinSession', { joinCode: code }, function () {
            window.location.href = 'session.html?code=' + encodeURIComponent(code);
        }).fail(function (xhr) {
            toastr.error(xhr.responseText || "No session found for that code.");
        });
    }, this);

    this.handleJoinEnterKey = function (data, event) {
        if (event.which === 13) {
            this.joinSession();
        }
        return true;
    };

    function fetchPendingInvites() {
        $.get('/Sessions/GetMyInvites')
            .done(function (data) {
                self.globalPendingInvites(data || []);
            });
    }

    self.acceptInvite = function (invite) {
        $.post('/Sessions/AcceptInvite', { sessionId: invite.sessionId })
            .done(function () {
                self.globalPendingInvites.remove(invite);
                toastr.success("Co-host invitation accepted!");
            })
            .fail(function (xhr) {
                toastr.error(xhr.responseText || "Couldn't accept invitation.");
            });
    };

    self.rejectInvite = function (invite) {
        $.post('/Sessions/RejectInvite', { sessionId: invite.sessionId })
            .done(function () {
                self.globalPendingInvites.remove(invite);
                toastr.success("Co-host invitation rejected.");
            })
            .fail(function (xhr) {
                toastr.error(xhr.responseText || "Couldn't reject invitation.");
            });
    };

    
    $.get('/Auth/Status')
        .done(function (data) {
            self.isLoggedIn(true);
            self.phoneNumber(data.phoneNumber);
            fetchPendingInvites();
            refreshMySessionsDisplay();
            refreshMySchedulesDisplay();
        })
        .fail(function () {
            self.isLoggedIn(false);
        });
}

$(document).ready(function () {
    ko.applyBindings(new HomeViewModel());
});
