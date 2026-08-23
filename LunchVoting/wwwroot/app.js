function LunchViewModel() {
    const self = this;

    self.isLoggedIn = ko.observable(false);
    self.phoneNumber = ko.observable("");
    self.sessionName = ko.observable("Loading...");
    self.isLoading = ko.observable(true);
    self.sessionId = ko.observable(null);
    self.isClosed = ko.observable(false);
    self.expiresAt = ko.observable(null);
    self.countdownDisplay = ko.observable("");
    self.isCreator = ko.observable(false);
    self.hasVoted = ko.observable(false);
    self.stagedVotes = ko.observableArray([]);
    self.winningRestaurantId = ko.observable(null);
    self.trendingRestaurants = ko.observableArray([]);
    self.isCoHost = ko.observable(false);
    self.coHosts = ko.observableArray([]);
    self.sessionPendingInvites = ko.observableArray([]);
    self.newCoHostPhone = ko.observable("");
    self.globalPendingInvites = ko.observableArray([]);
    self.isWaitingRoom = ko.observable(false);
    self.nextStartTime = ko.observable("");
    self.lastWinner = ko.observable(null);

    self.restaurants = ko.observableArray([]);
    self.maxPoints = ko.pureComputed(function () {
        if (self.restaurants().length === 0) return 1;
        const points = self.restaurants().map(r => r.totalPoints ? r.totalPoints() : 0);
        const max = Math.max(...points);
        return max > 0 ? max : 1;
    });
    self.newRestaurantName = ko.observable("");

    let pollHandle = null;
    let joinCode = null;

    toastr.options = {
        "positionClass": "toast-center-center",
        "timeOut": "3500"
    };

    function getQueryParam(name) {
        const params = new URLSearchParams(window.location.search);
        return params.get(name);
    }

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
                initSession();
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
                stopPolling();
                stopCountdownTimer();
            })
            .fail(function () {
                toastr.error("Failed to log out.");
            });
    };

    self.refresh = function () {
        if (!self.sessionId()) return;

        $.post('/Restaurants/GetRestaurants', { sessionId: self.sessionId() })
            .done(function (data) {
                self.restaurants(ko.utils.arrayMap(data, function (r, i) {
                    return {
                        id: r.id,
                        name: r.name,
                        totalPoints: ko.observable(r.totalPoints || 0),
                        rank: r.rank,
                        order: i
                    };
                }));
                
                self.restaurants.sort(function (a, b) {
                    if (self.hasVoted()) {
                        if (a.rank && b.rank) return a.rank - b.rank;
                        if (a.rank) return -1;
                        if (b.rank) return 1;
                        return a.order - b.order;
                    }
                    return a.order - b.order;
                });
            })
            .fail(function () {
                toastr.error("Couldn't refresh restaurants.");
            });

        $.post('/Sessions/GetStatus', { sessionId: self.sessionId() })
            .done(function (status) {
                applyStatus(status);
            });
    };

    function applyStatus(status) {
        self.isClosed(status.isClosed);
        self.expiresAt(new Date(status.expiresAt));
        self.winningRestaurantId(status.winningRestaurantId);
        updateCountdownDisplay();

        if (status.isClosed) {
            stopPolling();
            stopCountdownTimer();
        } else {
            startCountdownTimer();
        }
    }

    function startPolling() {
        if (pollHandle) return;
        pollHandle = setInterval(self.refresh, 4000);
    }

    function stopPolling() {
        if (pollHandle) {
            clearInterval(pollHandle);
            pollHandle = null;
        }
    }

    let countdownHandle = null;

    function updateCountdownDisplay() {
        if (self.isClosed() || !self.expiresAt()) {
            self.countdownDisplay("");
            return;
        }

        const msRemaining = self.expiresAt().getTime() - Date.now();

        if (msRemaining <= 0) {
            self.countdownDisplay("00:00:00");
            return;
        }

        const totalSeconds = Math.floor(msRemaining / 1000);
        const hours = Math.floor(totalSeconds / 3600);
        const minutes = Math.floor((totalSeconds % 3600) / 60);
        const seconds = totalSeconds % 60;

        const pad = (num) => String(num).padStart(2, '0');

        self.countdownDisplay(`${pad(hours)}:${pad(minutes)}:${pad(seconds)}`);
    }

    function startCountdownTimer() {
        if (countdownHandle) return;
        countdownHandle = setInterval(updateCountdownDisplay, 1000);
    }

    function stopCountdownTimer() {
        if (countdownHandle) {
            clearInterval(countdownHandle);
            countdownHandle = null;
        }
    }

    self.addRestaurant = function () {
        let name = (self.newRestaurantName() || "").replace(/\s+/g, ' ').trim();
        self.newRestaurantName(name);
        if (!name) return;
        if (name.length > 32) {
            toastr.error("Restaurant name cannot exceed 32 characters.");
            return;
        }
        $.post('/Restaurants/AddRestaurant', { sessionId: self.sessionId(), name: name })
            .done(function () {
                self.newRestaurantName("");
                toastr.success("Restaurant added successfully!");
                self.refresh();
            })
            .fail(function (xhr) {
                toastr.error(xhr.responseText || "Couldn't add restaurant.");
            });
    };

    self.handleEnterKey = function (data, event) {
        if (event.which === 13) {
            self.addRestaurant();
        }
        return true;
    };

    self.toggleRank = function (restaurant) {
        if (self.stagedVotes.indexOf(restaurant.id) >= 0) {
            self.stagedVotes.remove(restaurant.id);
        } else {
            if (self.stagedVotes().length < 3) {
                self.stagedVotes.push(restaurant.id);
            } else {
                toastr.warning("You can only select up to 3 restaurants.");
            }
        }
    };

    self.submitRankedVotes = function () {
        if (self.stagedVotes().length === 0) return;
        $.ajax({
            url: '/Restaurants/VoteRestaurant',
            type: 'POST',
            data: {
                sessionId: self.sessionId(),
                rankedRestaurantIds: self.stagedVotes()
            },
            traditional: true
        })
            .done(function () {
                self.stagedVotes.removeAll();
                self.hasVoted(true);
                toastr.success("Votes submitted successfully!");
                self.refresh();
            })
            .fail(function (xhr) {
                if (xhr.status === 409) {
                    toastr.warning("You've already voted in this session.");
                    self.hasVoted(true);
                    self.stagedVotes.removeAll();
                } else {
                    toastr.error(xhr.responseText || "Couldn't submit your votes.");
                }
            });
    };

    self.undoVote = function () {
        $.post('/Restaurants/UndoVote', { sessionId: self.sessionId() })
            .done(function () {
                self.hasVoted(false);
                self.stagedVotes.removeAll();
                toastr.success("Votes undone!");
                self.refresh();
            })
            .fail(function (xhr) {
                toastr.error(xhr.responseText || "Couldn't undo your votes.");
            });
    };

    self.closeSession = function () {
        $.post('/Sessions/CloseSession', { sessionId: self.sessionId() })
            .done(function () {
                toastr.success("Session closed.");
                self.refresh();
            })
            .fail(function () {
                toastr.error("Couldn't close the session.");
            });
    };

    self.winnerName = ko.pureComputed(function () {
        if (!self.isClosed() || !self.winningRestaurantId()) return "";
        const winner = self.restaurants().find(r => r.id === self.winningRestaurantId());
        return winner ? winner.name : "";
    });

    self.isWinner = function (restaurant) {
        return self.isClosed() && self.winnerName() === restaurant.name;
    };

    self.inviteCoHost = function () {
        const phone = (self.newCoHostPhone() || "").trim();
        if (!/^[0-9]{11}$/.test(phone)) {
            toastr.error("Phone number must be exactly 11 digits.");
            return;
        }

        if (self.coHosts.indexOf(phone) >= 0) {
            toastr.warning("This phone number is already a co-host.");
            return;
        }

        if (self.sessionPendingInvites.indexOf(phone) >= 0) {
            toastr.warning("An invitation is already pending for this phone number.");
            return;
        }

        $.post('/Sessions/InviteCoHost', { sessionId: self.sessionId(), coHostPhone: phone })
            .done(function () {
                if (self.sessionPendingInvites.indexOf(phone) === -1) {
                    self.sessionPendingInvites.push(phone);
                }
                self.newCoHostPhone("");
                toastr.success("Co-host invitation sent!");
            })
            .fail(function (xhr) {
                toastr.error(xhr.responseText || "Couldn't send co-host invitation.");
            });
    };

    self.removeCoHost = function (phone) {
        if (confirm("Are you sure you want to remove " + phone + " as a co-host?")) {
            $.post('/Sessions/RemoveCoHost', { sessionId: self.sessionId(), coHostPhone: phone })
                .done(function () {
                    self.coHosts.remove(phone);
                    toastr.success("Co-host removed.");
                })
                .fail(function (xhr) {
                    toastr.error(xhr.responseText || "Couldn't remove co-host.");
                });
        }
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

    function initSession() {
        self.isLoading(true);
        joinCode = getQueryParam('code');

        if (!joinCode) {
            toastr.error("No session code provided.");
            self.isLoading(false);
            return;
        }

        $.post('/Sessions/JoinSession', { joinCode: joinCode })
            .done(function (session) {
                self.isLoggedIn(true);

                
                if (session.isWaitingRoom) {
                    self.isWaitingRoom(true);
                    self.sessionName(session.teamName);

                    
                    self.lastWinner(session.lastWinner || null);

                    if (session.isScheduleClosed) {
                        self.nextStartTime("This schedule has ended.");
                    } else {
                        const nextStart = new Date(session.nextStartTime);
                        self.nextStartTime(nextStart.toLocaleString(undefined, {
                            weekday: 'long', month: 'short', day: 'numeric',
                            hour: 'numeric', minute: '2-digit'
                        }));

                        setTimeout(function () {
                            if (self.isWaitingRoom()) {
                                initSession();
                            }
                        }, 5000);
                    }

                    self.isLoading(false);

                    return;
                }

                self.isWaitingRoom(false);
                self.sessionName(session.name);
                self.sessionId(session.sessionId);
                self.hasVoted(session.hasVoted);
                self.isCreator(session.isCreator);
                self.isCoHost(session.isCoHost);
                self.coHosts(session.coHosts || []);
                self.sessionPendingInvites(session.pendingCoHosts || []);

                applyStatus(session);
                self.refresh();

                if (!session.isClosed) {
                    startPolling();
                }
                self.isLoading(false);
            })
            .fail(function (xhr) {
                if (xhr.status === 401) {
                    self.isLoggedIn(false);
                } else {
                    toastr.error(xhr.responseText || "No session found for that code.");
                }
                self.isLoading(false);
            });

        $.get('/Restaurants/GetTrendingRestaurants')
            .done(function (data) {
                self.trendingRestaurants(data);
            });
    }

    (function init() {
        
        $.get('/Auth/Status')
            .done(function (data) {
                self.isLoggedIn(true);
                self.phoneNumber(data.phoneNumber);
                fetchPendingInvites();
                initSession();
            })
            .fail(function () {
                self.isLoggedIn(false);
                
                joinCode = getQueryParam('code');
                if (joinCode) {
                    self.sessionName("Join Voting Session");
                }
                self.isLoading(false);
            });
    })();
}

$(document).ready(function () {
    ko.applyBindings(new LunchViewModel());
});