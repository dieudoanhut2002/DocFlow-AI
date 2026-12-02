document.addEventListener('DOMContentLoaded', () => {
    const badge = document.getElementById('notif-unread-badge');
    if (badge) {
        fetch('/Notifications/UnreadCount')
            .then(r => r.ok ? r.json() : null)
            .then(data => {
                if (data && data.count > 0) {
                    badge.textContent = data.count;
                    badge.classList.remove('d-none');
                }
            })
            .catch(() => { });
    }

    document.querySelectorAll('[data-confirm]').forEach(el => {
        el.addEventListener('click', (e) => {
            if (!confirm(el.getAttribute('data-confirm') || 'Xác nhận thực hiện thao tác này?')) {
                e.preventDefault();
            }
        });
    });

    const toggleBtn = document.getElementById('sidebarToggleBtn');
    const sidebar = document.getElementById('dfSidebar');
    if (toggleBtn && sidebar) {
        toggleBtn.addEventListener('click', () => sidebar.classList.toggle('show'));
    }
});
