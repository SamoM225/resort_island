<?php

use Illuminate\Support\Facades\Route;

test('version returns the commit of the running build', function () {
    config(['app.commit' => 'abc123']);

    $this->getJson('/version')
        ->assertOk()
        ->assertExactJson(['commit' => 'abc123', 'environment' => 'testing']);
});

test('version returns null when the build has no commit', function () {
    config(['app.commit' => null]);

    $this->getJson('/version')
        ->assertOk()
        ->assertJsonPath('commit', null);
});

test('https urls are generated behind a tls-terminating proxy', function () {
    Route::get('/test-proxy-url', fn () => url('/admin'));

    $this->get('/test-proxy-url', ['X-Forwarded-Proto' => 'https', 'X-Forwarded-Host' => 'resort.example.test'])
        ->assertOk()
        ->assertSeeText('https://resort.example.test/admin');
});
